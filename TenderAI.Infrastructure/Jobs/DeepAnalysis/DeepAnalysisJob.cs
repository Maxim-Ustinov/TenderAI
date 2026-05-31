using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Services;
using TenderAI.Core.Utils;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    public class DeepAnalysisJob
    {
        private const string WaitingCustomerStatsStatus = "waiting_customer_stats";

        // camelCase для JSON-полей в БД — Flutter-модели читают именно так
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        private readonly ILogger<DeepAnalysisJob> _log;
        private readonly AppDbContext _db;
        private readonly HttpClient _http;
        private readonly GoszakupkiParser _parser;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly IDocumentDownloader _downloader;
        private readonly IDocumentTextExtractor _extractor;
        private readonly IAttachmentStorage _storage;
        private readonly TenderAnalysisGptService _gpt;
        private readonly ITokenUsageTracker _usageTracker;

        private readonly int _minProfitability;
        private readonly int _maxFiles;
        private readonly int _maxChars;
        private readonly int _readinessWaitHours;

        public DeepAnalysisJob(
            ILogger<DeepAnalysisJob> log,
            AppDbContext db,
            HttpClient http,
            GoszakupkiParser parser,
            IRawHtmlStore rawHtmlStore,
            IDocumentDownloader downloader,
            IDocumentTextExtractor extractor,
            IAttachmentStorage storage,
            TenderAnalysisGptService gpt,
            ITokenUsageTracker usageTracker,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _http = http;
            _parser = parser;
            _rawHtmlStore = rawHtmlStore;
            _downloader = downloader;
            _extractor = extractor;
            _storage = storage;
            _gpt = gpt;
            _usageTracker = usageTracker;

            _minProfitability = config.GetValue<int?>("DeepAnalysis:MinProfitability") ?? 50;
            _maxFiles = config.GetValue<int?>("DeepAnalysis:MaxFilesPerTender") ?? 20;
            _maxChars = config.GetValue<int?>("DeepAnalysis:MaxTotalTextChars") ?? 200_000;
            _readinessWaitHours = config.GetValue<int?>("DeepAnalysis:ReadinessWaitHours") ?? 2;
        }

        // Hangfire ретраит 5 раз с базовой задержкой; при превышении — Failed-состояние видно в дашборде.
        // НЕТ DisableConcurrentExecution — он блокирует ВСЕ Run() по имени метода (даже с разными
        // tenderId), создавая глобальное узкое место. Параллельность ограничивается семафором
        // внутри GptRuntime (max 20 одновременных GPT-вызовов) — этого достаточно.
        [AutomaticRetry(Attempts = 5, DelaysInSeconds = new[] { 300, 900, 1800, 3600, 7200 })]
        public async Task Run(Guid tenderId, bool forceReanalyze = false)
        {
            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));

            if (!hasActivePro)
            {
                // PRO мог истечь между enqueue и стартом job'а. Откатываем 'pending'
                // в null, иначе тендер застрянет навсегда: DeepAnalysisEnqueueJob
                // подбирает только null/failed_budget. Когда PRO вернётся —
                // EnqueueJob снова его подхватит. 'done' не трогаем (force-reanalyze).
                await _db.TenderScores
                    .Where(s => s.TenderId == tenderId && s.DeepStatus == "pending")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeepStatus, (string?)null));
                _log.LogDebug("Tender {Id}: no active PRO users, skipping deep analysis", tenderId);
                return;
            }

            var tender = await _db.Tenders
                .Include(t => t.Customer)
                .Include(t => t.TenderProcedure)
                .Include(t => t.ContractPrice)
                .Include(t => t.TenderScore)
                .Include(t => t.Lots.OrderBy(l => l.LotNumber))
                .FirstOrDefaultAsync(t => t.Id == tenderId);

            if (tender == null)
            {
                _log.LogInformation("Tender {Id} not found, skipping deep analysis", tenderId);
                return;
            }

            // 1. Готовность HtmlParseJob (детальная страница распарсена)
            //    Сигнал — есть Customer.Email. Если HtmlParseJob не успел и тендер свежий —
            //    бросаем исключение, Hangfire ретраит.
            var publishedAt = tender.PublishedAt ?? DateTime.UtcNow;
            var waitDeadline = publishedAt.AddHours(_readinessWaitHours);
            if (string.IsNullOrEmpty(tender.Customer?.Email) && DateTime.UtcNow < waitDeadline)
            {
                throw new InvalidOperationException(
                    $"Tender {tenderId} HTML not yet enriched (waiting for HtmlParseJob)");
            }

            // 2. Готовность ScoringJob (быстрый scoring сделан)
            if (tender.TenderScore == null && DateTime.UtcNow < waitDeadline)
            {
                throw new InvalidOperationException(
                    $"Tender {tenderId} not yet scored (waiting for ScoringJob)");
            }

            // 3. Если TenderScore до сих пор null после дедлайна — пропускаем, нечего обогащать
            var score = tender.TenderScore;
            if (score == null)
            {
                _log.LogInformation("Tender {Id}: TenderScore still null after deadline, skipping", tenderId);
                return;
            }

            // 4. Не делаем повторно, если не запрошен force-reanalyze (используется UpdateCheckJob'ом)
            if (!forceReanalyze && (score.DeepStatus == "done" || score.DeepStatus == "skipped"))
            {
                _log.LogDebug("Tender {Id}: deep analysis already {Status}", tenderId, score.DeepStatus);
                return;
            }

            // 5. Pre-filter по Profitability
            if (score.Profitability < _minProfitability)
            {
                score.DeepStatus = "skipped";
                await _db.SaveChangesAsync();
                _log.LogInformation("Tender {Id}: skipped (Profitability {P} < {Min})",
                    tenderId, score.Profitability, _minProfitability);
                return;
            }

            var customerStats = await LoadCustomerStatsAsync(tender);
            if (!await IsCustomerStatsReadyAsync(tender, customerStats))
            {
                score.DeepStatus = WaitingCustomerStatsStatus;
                await _db.SaveChangesAsync();
                _log.LogInformation(
                    "Tender {Id}: waiting for customer stats (inn={Inn})",
                    tenderId,
                    NormalizeInn(tender.Customer?.Inn));
                return;
            }

            // 5a. Ранний budget guard: не качаем файлы и не тратим S3 трафик
            //     если на сегодня лимит уже выбран. "failed_budget" подхватит
            //     DeepAnalysisEnqueueJob на следующий день (когда счётчик обнулится).
            var earlyBudget = await _usageTracker.CheckBudgetAsync();
            if (earlyBudget.Exceeded)
            {
                score.DeepStatus = "failed_budget";
                await _db.SaveChangesAsync();
                _log.LogWarning(
                    "Tender {Id}: deferred — daily budget already exceeded ({Cost:F2} ₽ / {Budget:F2} ₽)",
                    tenderId, earlyBudget.CurrentCostRub, earlyBudget.BudgetRub);
                return;
            }

            score.DeepStatus = "pending";
            await _db.SaveChangesAsync();

            try
            {
                await ProcessAsync(tender, score, forceReanalyze, customerStats);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Deep analysis failed for tender {Id}", tenderId);
                score.DeepStatus = "failed";
                await _db.SaveChangesAsync();
                throw; // отдадим в Hangfire для retry
            }
        }

        private async Task ProcessAsync(
            Tender tender,
            TenderScore score,
            bool forceReanalyze,
            CustomerProfileStats? customerStats)
        {
            // 6. Построение URL вкладки документов из основного URL тендера
            if (string.IsNullOrEmpty(tender.Url))
            {
                score.DeepStatus = "skipped";
                await _db.SaveChangesAsync();
                _log.LogWarning("Tender {Id}: no Url, skipping", tender.Id);
                return;
            }
            var docsUrl = GoszakupkiParser.BuildDocumentsUrl(tender.Url);

            // 7. Скачать HTML вкладки документов и извлечь ссылки
            string docsHtml;
            try { docsHtml = await _http.GetStringAsync(docsUrl); }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Tender {Id}: failed to fetch documents page {Url}", tender.Id, docsUrl);
                score.DeepStatus = "skipped";
                await _db.SaveChangesAsync();
                return;
            }

            await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                Source: "deep-analysis-documents",
                Url: docsUrl,
                Html: docsHtml,
                TenderId: tender.Id,
                ExternalId: tender.ExternalId,
                LawType: tender.LawType));

            var links = _parser.ExtractDocumentLinks(docsHtml, tender.LawType);
            if (links.Count == 0)
            {
                await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                    Source: "deep-analysis-documents",
                    Url: docsUrl,
                    Html: docsHtml,
                    TenderId: tender.Id,
                    ExternalId: tender.ExternalId,
                    LawType: tender.LawType,
                    Reason: "no-document-links"));

                score.DeepStatus = "skipped";
                await _db.SaveChangesAsync();
                _log.LogInformation("Tender {Id}: no document links found, skipping", tender.Id);
                return;
            }

            // 8. Лимит на число файлов
            var picked = links.Take(_maxFiles).ToList();
            var attachments = new List<TenderAttachment>();
            var combined = new StringBuilder();
            int extractedOk = 0, ocrSkipped = 0, formatSkipped = 0, downloadFailed = 0;

            foreach (var link in picked)
            {
                var dl = await _downloader.DownloadAndStoreAsync(
                    link.Url, tender.Id, link.FileName, link.ContentType);
                if (dl == null) { downloadFailed++; continue; }

                var attach = new TenderAttachment
                {
                    Id = Guid.NewGuid(),
                    TenderId = tender.Id,
                    FileName = dl.FileName,
                    OriginalUrl = dl.OriginalUrl,
                    S3Key = dl.S3Key,
                    FileHash = dl.FileHash,
                    FileSize = dl.FileSize,
                    ContentType = dl.ContentType,
                    DownloadedAt = DateTime.UtcNow
                };
                attachments.Add(attach);

                // Скачиваем обратно из S3, чтобы извлечь текст
                byte[] bytes;
                try
                {
                    using var stream = await _storage.DownloadAsync(dl.S3Key);
                    using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms);
                    bytes = ms.ToArray();
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Tender {Id}: failed to re-download {Key} from S3", tender.Id, dl.S3Key);
                    continue;
                }

                var extResult = _extractor.Extract(bytes, dl.FileName);

                if (extResult.OcrNeeded) ocrSkipped++;
                else if (extResult.Skipped) formatSkipped++;
                else if (!string.IsNullOrWhiteSpace(extResult.Text))
                {
                    extractedOk++;
                    combined.AppendLine($"### {link.Section ?? "—"} / {link.FileName}");
                    if (!string.IsNullOrEmpty(link.Description))
                        combined.AppendLine($"({link.Description})");
                    combined.AppendLine(extResult.Text);
                    combined.AppendLine();
                }
            }

            _log.LogInformation(
                "Tender {Id}: docs processed — extracted={Ok}, ocrNeeded={Ocr}, unsupportedFormat={Fmt}, downloadFailed={Fail}",
                tender.Id, extractedOk, ocrSkipped, formatSkipped, downloadFailed);

            // 9. Сохраняем attachments в БД до GPT-вызова — на случай если он упадёт,
            //    у нас останется trail скачанных файлов
            if (attachments.Count > 0)
            {
                _db.TenderAttachments.AddRange(attachments);
                await _db.SaveChangesAsync();
            }

            var documentsText = combined.ToString();
            if (documentsText.Length > _maxChars)
                documentsText = documentsText[.._maxChars];

            if (documentsText.Length < 500)
            {
                score.DeepStatus = "skipped";
                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogInformation("Tender {Id}: documents text too short ({Len} chars), skipping",
                    tender.Id, documentsText.Length);
                return;
            }

            var fingerprint = AttachmentsFingerprintCalculator.Compute(attachments.Select(a => a.FileHash));
            var customerInn = NormalizeInn(tender.Customer?.Inn);

            // 9.4. Самопроверка: если форс-переанализ, но fingerprint совпал с прошлым — документы
            //      не менялись с последнего анализа, GPT не вызываем. UpdateCheckJob увидел
            //      изменение в шапке (например смену этапа), но файлы те же → реальной работы нет.
            if (forceReanalyze && !string.IsNullOrEmpty(score.AttachmentsFingerprint)
                && score.AttachmentsFingerprint == fingerprint)
            {
                score.DeepStatus = "done";
                score.DeepAnalyzedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogInformation(
                    "Tender {Id}: force-reanalyze SKIPPED (fingerprint unchanged: {Fp})",
                    tender.Id, fingerprint);
                return;
            }

            // 9.5. Кеш по fingerprint — если идентичный набор файлов уже был проанализирован
            //      на другом тендере, копируем результат без GPT-вызова. Это спасает например
            //      когда один тендер опубликован на двух площадках с одинаковым пакетом.
            var cachedQuery = _db.TenderScores
                .AsNoTracking()
                .Where(s =>
                    s.AttachmentsFingerprint == fingerprint
                    && s.DeepStatus == "done"
                    && s.TenderId != tender.Id);

            // После Блока 8 deep-analysis зависит не только от документов,
            // но и от истории заказчика. Поэтому cache можно брать только
            // для того же ИНН, иначе перетащим чужой customerReliability.
            // Если у текущего тендера ИНН пустой (редко, но бывает на 223) —
            // источник тоже должен быть с пустым ИНН, иначе подтянем чужие
            // данные из ApplyCustomerStats.
            if (!string.IsNullOrWhiteSpace(customerInn))
            {
                cachedQuery = cachedQuery.Where(s =>
                    s.Tender != null
                    && s.Tender.Customer != null
                    && s.Tender.Customer.Inn == customerInn);
            }
            else
            {
                cachedQuery = cachedQuery.Where(s =>
                    s.Tender == null
                    || s.Tender.Customer == null
                    || s.Tender.Customer.Inn == null
                    || s.Tender.Customer.Inn == "");
            }

            // Если AI-портрет заказчика был сгенерирован позже старого deep-analysis,
            // старый cache не содержит новый customer history context.
            if (customerStats?.AiSummaryGeneratedAt is DateTime aiGeneratedAt)
                cachedQuery = cachedQuery.Where(s => s.DeepAnalyzedAt != null && s.DeepAnalyzedAt >= aiGeneratedAt);

            var cached = await cachedQuery.FirstOrDefaultAsync();

            if (cached != null)
            {
                score.Summary = cached.Summary;
                // Description не копируем из кеша — это per-tender быстрый скоринг,
                // а не deep-поле (иначе вернётся дубль СВОДКА/AI-ОЦЕНКА).
                score.OverallScore = cached.OverallScore;
                score.Recommendation = cached.Recommendation;
                score.Confidence = cached.Confidence;
                score.ScoreBreakdown = cached.ScoreBreakdown;
                score.TechnicalRequirements = cached.TechnicalRequirements;
                score.Risks = cached.Risks;
                score.RequirementsForBidder = cached.RequirementsForBidder;
                score.AttachmentsFingerprint = fingerprint;
                score.DeepAnalyzedAt = DateTime.UtcNow;
                score.DeepStatus = "done";
                score.TokensUsed = 0; // экономия — GPT не вызывался
                if (cached.Profitability > 0) score.Profitability = cached.Profitability;
                if (cached.Competition > 0) score.Competition = cached.Competition;

                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogInformation(
                    "Tender {Id}: deep analysis COPIED from cache (fingerprint {Fp})",
                    tender.Id, fingerprint);
                return;
            }

            // 9.6. Budget guard — если сегодня уже превышен лимит расходов на GPT,
            //      не вызываем модель. Тендер вернётся в очередь следующим тиком
            //      DeepAnalysisEnqueueJob (на новый день счётчик = 0, recovery автоматический).
            var budget = await _usageTracker.CheckBudgetAsync();
            if (budget.Exceeded)
            {
                score.DeepStatus = "failed_budget";
                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogWarning(
                    "Tender {Id}: daily budget exceeded ({Cost:F2} ₽ / {Budget:F2} ₽), deferred to next day",
                    tender.Id, budget.CurrentCostRub, budget.BudgetRub);
                return;
            }

            // 10. GPT
            var analysis = await _gpt.DeepAnalyze(tender, documentsText, customerStats);
            if (analysis == null)
            {
                score.DeepStatus = "failed";
                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogWarning("Tender {Id}: DeepAnalyze returned null", tender.Id);
                return;
            }

            // 10.1. Записываем расход токенов в DailyTokenUsage (атомарный UPSERT).
            //       Proxyapi.ru/OpenAI SDK иногда не отдаёт раздельно input/output.
            //       Если split null — восстанавливаем из total пропорцией ~85/15
            //       (типично для DeepAnalyze: огромный документный input + короткий JSON output).
            var total = analysis.TokensUsed ?? ((analysis.TokensIn ?? 0) + (analysis.TokensOut ?? 0));
            var tokensIn = analysis.TokensIn ?? (int)(total * 0.85);
            var tokensOut = analysis.TokensOut ?? (total - tokensIn);
            await _usageTracker.RecordUsageAsync(tokensIn, tokensOut);

            // 10.2. Применяем точные агрегаты заказчика и считаем totals в коде
            DeepAnalysisAggregator.ApplyCustomerStats(analysis, customerStats);
            DeepAnalysisAggregator.FillAggregates(analysis);

            // 11. Запись результата в TenderScore
            score.Summary = analysis.Summary;
            // Description НЕ трогаем: это пояснение быстрого скоринга (ScoringJob),
            // оно живёт в карточке "AI-ОЦЕНКА" рядом с Выгодностью/Конкуренцией.
            // Summary — отдельная секция "СВОДКА". Раньше здесь был дубль текста.
            score.OverallScore = analysis.OverallScore;
            score.Recommendation = analysis.Recommendation;
            score.Confidence = analysis.Confidence;
            score.ScoreBreakdown = analysis.Scores != null ? JsonSerializer.Serialize(analysis.Scores, JsonOpts) : null;
            score.TechnicalRequirements = analysis.TechnicalRequirements != null
                ? JsonSerializer.Serialize(analysis.TechnicalRequirements, JsonOpts) : null;
            score.Risks = analysis.Risks != null ? JsonSerializer.Serialize(analysis.Risks, JsonOpts) : null;
            score.RequirementsForBidder = analysis.RequirementsForBidder != null
                ? JsonSerializer.Serialize(analysis.RequirementsForBidder, JsonOpts) : null;
            score.DeepStatus = "done";
            score.DeepAnalyzedAt = DateTime.UtcNow;
            score.AttachmentsFingerprint = fingerprint;
            score.TokensUsed = analysis.TokensUsed;

            // Обновляем Profitability/Competition итогами из breakdown (если есть)
            if (analysis.Scores?.Profitability != null)
                score.Profitability = analysis.Scores.Profitability.Total;
            if (analysis.Scores?.Competition != null)
                score.Competition = analysis.Scores.Competition.Total;

            await _db.SaveChangesAsync();

            // 12. Чистим S3 и помечаем attachments soft-deleted
            await CleanupAttachmentsAsync(attachments);

            _log.LogInformation(
                "Tender {Id}: deep analysis DONE (overall={Overall}, recommendation={Rec}, tokens={Tokens})",
                tender.Id, score.OverallScore, score.Recommendation, score.TokensUsed);
        }

        private async Task CleanupAttachmentsAsync(List<TenderAttachment> attachments)
        {
            foreach (var attach in attachments)
            {
                if (string.IsNullOrEmpty(attach.S3Key)) continue;
                try
                {
                    await _storage.DeleteAsync(attach.S3Key);
                    attach.S3Key = null;
                    attach.DeletedAt = DateTime.UtcNow;
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Failed to delete S3 key {Key}", attach.S3Key);
                }
            }
            await _db.SaveChangesAsync();
        }

        private Task<CustomerProfileStats?> LoadCustomerStatsAsync(Tender tender)
        {
            var inn = NormalizeInn(tender.Customer?.Inn);
            if (string.IsNullOrWhiteSpace(inn))
                return Task.FromResult<CustomerProfileStats?>(null);

            return _db.CustomerProfileStats
                .AsNoTracking()
                .Include(s => s.CustomerProfile)
                .FirstOrDefaultAsync(s => s.CustomerProfile != null && s.CustomerProfile.Inn == inn);
        }

        private static string NormalizeInn(string? inn)
        {
            return string.IsNullOrWhiteSpace(inn)
                ? ""
                : Regex.Replace(inn, @"\D+", "");
        }

        private async Task<bool> IsCustomerStatsReadyAsync(Tender tender, CustomerProfileStats? stats)
        {
            var inn = NormalizeInn(tender.Customer?.Inn);
            if (!InnUtil.IsValid(inn))
                return true;

            if (stats == null)
                return false;

            if (!stats.StatsCompletedAt.HasValue)
                return false;

            // Один проход по контрактам заказчика вместо 4 отдельных запросов:
            // есть ли незавершённые детали + самая поздняя отметка изменения.
            // НЕ полагаемся на stats.TotalContracts — снапшот мог устареть (новые
            // контракты уже в БД, а CustomerStatsRecalcJob ещё не отработал), иначе
            // DeepAnalysis запустится по пустому baseline заказчика.
            // GROUP BY константе: пустой набор → 0 строк → agg == null → ждать нечего.
            var agg = await _db.Contracts
                .AsNoTracking()
                .Where(c => c.CustomerInn == inn)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    PendingCount = g.Sum(c => c.DetailsParsedAt == null ? 1 : 0),
                    MaxDetailsParsedAt = g.Max(c => c.DetailsParsedAt),
                    MaxUpdatedAt = g.Max(c => c.UpdatedAt),
                    MaxLastSyncedAt = g.Max(c => (DateTime?)c.LastSyncedAt)
                })
                .FirstOrDefaultAsync();

            if (agg == null)
                return true;
            if (agg.PendingCount > 0)
                return false;

            var latestContractChangedAt = new[]
            {
                agg.MaxDetailsParsedAt,
                agg.MaxUpdatedAt,
                agg.MaxLastSyncedAt
            }.Max();

            return latestContractChangedAt == null
                || stats.StatsCompletedAt.Value >= latestContractChangedAt.Value;
        }

    }
}
