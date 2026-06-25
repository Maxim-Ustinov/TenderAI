using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Services;
using TenderAI.Core.Utils;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    // Анализ тендера в ДВА состояния (один конвейер):
    //   Состояние-1 (preliminary) — сухой анализ по документам БЕЗ заказчика.
    //     Заполняет Profitability/Competition (Free-балл) + глубокие поля как
    //     предварительные. Идёт для ВСЕХ тендеров, без PRO-гейта.
    //   Состояние-2 (done) — учёт заказчика (PRO). Дешёвый combine-проход:
    //     берёт готовый preliminary + историю заказчика, НЕ перечитывает
    //     документы. Не трогает Profitability/Competition (Free остаётся
    //     customer-free). Идёт только когда числа заказчика готовы И в системе
    //     есть активный PRO.
    public class DeepAnalysisJob
    {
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
            var tender = await _db.Tenders
                .Include(t => t.Customer)
                .Include(t => t.TenderProcedure)
                .Include(t => t.ContractPrice)
                .Include(t => t.TenderScore)
                .Include(t => t.Lots.OrderBy(l => l.LotNumber))
                .FirstOrDefaultAsync(t => t.Id == tenderId);

            if (tender == null)
            {
                _log.LogInformation("Tender {Id} not found, skipping analysis", tenderId);
                return;
            }

            var nowUtc = DateTime.UtcNow;

            // 1. TenderScore раньше создавал ScoringJob; теперь его нет — создаём
            //    здесь, состояние-1 заполнит поля. Создаём до readiness-guard,
            //    чтобы просроченные тендеры можно было пометить skipped без GPT.
            var score = tender.TenderScore;
            if (score == null)
            {
                score = new TenderScore
                {
                    Id = Guid.NewGuid(),
                    TenderId = tender.Id,
                    CreatedAt = nowUtc
                };
                _db.TenderScores.Add(score);
            }

            if (!DeepAnalysisEligibility.IsActiveForDeepAnalysis(tender, nowUtc))
            {
                if (score.DeepStatus is null or "pending" or "failed" or "failed_budget" or "waiting_customer_stats")
                {
                    score.DeepStatus = "skipped";
                    await _db.SaveChangesAsync();
                }

                _log.LogInformation(
                    "Tender {Id}: skipped deep analysis — deadline expired or stage is inactive ({Stage}, deadline={Deadline})",
                    tenderId,
                    tender.Stage,
                    tender.TenderProcedure?.ApplicationDeadline);
                return;
            }

            // 2. Готовность HtmlParseJob (детальная страница распарсена). Сигнал —
            //    есть Customer.Email. Свежий тендер без обогащения → бросаем,
            //    Hangfire ретраит.
            var publishedAt = tender.PublishedAt ?? DateTime.UtcNow;
            var waitDeadline = publishedAt.AddHours(_readinessWaitHours);
            if (string.IsNullOrEmpty(tender.Customer?.Email) && nowUtc < waitDeadline)
            {
                throw new InvalidOperationException(
                    $"Tender {tenderId} HTML not yet enriched (waiting for HtmlParseJob)");
            }

            // 3. Уже финал — без форса не трогаем. "done" считаем финалом только с
            //    customer-aware итогом; legacy/неполный done не блокируем — его дешёвый
            //    догон делает ApplyCustomerContext по созреванию заказчика, а не этот путь.
            if (!forceReanalyze
                && ((score.DeepStatus == "done"
                        && score.CustomerAwareOverallScore.HasValue
                        && score.CustomerContextAppliedAt.HasValue)
                    || score.DeepStatus == "skipped"))
            {
                _log.LogDebug("Tender {Id}: analysis already {Status}", tenderId, score.DeepStatus);
                return;
            }

            // 4. Контекст заказчика (best-effort), готовность его ЧИСЕЛ и наличие PRO.
            //    Состояние-1 идёт для всех; состояние-2 (с заказчиком) — только при
            //    готовых числах заказчика И активном PRO в системе.
            var customerStats = await LoadCustomerStatsAsync(tender);
            var customerNumbersReady = await IsCustomerStatsReadyAsync(tender, customerStats);
            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));

            // 5. Ранний budget guard: не качаем документы, если лимит на сегодня выбран.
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
                await ProcessAsync(tender, score, customerStats, customerNumbersReady, hasActivePro);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Analysis failed for tender {Id}", tenderId);
                score.DeepStatus = "failed";
                await _db.SaveChangesAsync();
                throw; // отдадим в Hangfire для retry
            }
        }

        // Состояние-2 «в одиночку»: заказчик дозрел — берём УЖЕ готовый
        // preliminary из полей TenderScore (БЕЗ повторного чтения документов) и
        // досчитываем customer-aware результат. Вызывает обратный триггер
        // (CustomerAnalysisRequeueService). Profitability/Competition не трогаем.
        [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 300, 900 })]
        public async Task ApplyCustomerContext(Guid tenderId)
        {
            var tender = await _db.Tenders
                .Include(t => t.Customer)
                .Include(t => t.TenderScore)
                .FirstOrDefaultAsync(t => t.Id == tenderId);

            var score = tender?.TenderScore;
            if (tender == null || score == null) return;
            if (score.DeepStatus != "preliminary" && score.DeepStatus != "done") return;

            var customerStats = await LoadCustomerStatsAsync(tender);
            if (customerStats == null || !await IsCustomerStatsReadyAsync(tender, customerStats))
                return; // числа заказчика ещё не готовы — остаёмся в preliminary

            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));
            if (!hasActivePro) return; // PRO-контент не генерим без активного PRO

            // Уже done и контекст заказчика не устарел — нечего пересчитывать.
            var changedAt = Latest(customerStats.StatsCompletedAt, customerStats.AiSummaryGeneratedAt);
            if (score.DeepStatus == "done"
                && (changedAt == null
                    || (score.CustomerContextAppliedAt.HasValue
                        && score.CustomerContextAppliedAt.Value >= changedAt.Value)))
                return;

            var budget = await _usageTracker.CheckBudgetAsync();
            if (budget.Exceeded) return; // подхватится позже

            // Восстанавливаем preliminary из сохранённых полей (как текст для промпта).
            var preliminaryText =
                $"summary: {score.Summary}\n"
                + $"confidence: {score.Confidence}\n"
                + $"scores: {score.ScoreBreakdown}\n"
                + $"risks: {score.Risks}\n"
                + $"technicalRequirements: {score.TechnicalRequirements}\n"
                + $"requirementsForBidder: {score.RequirementsForBidder}";

            var combined = await _gpt.CombineWithCustomer(tender, preliminaryText, customerStats);
            if (combined == null)
            {
                _log.LogWarning("Tender {Id}: CombineWithCustomer (requeue) returned null", tenderId);
                return;
            }

            DeepAnalysisAggregator.ApplyCustomerStats(combined, customerStats);
            DeepAnalysisAggregator.FillAggregates(combined);

            var tk = SplitTokens(combined);
            await _usageTracker.RecordUsageAsync(tk.In, tk.Out);

            ApplyDeepFields(score, combined, customerAware: true); // Profitability/Competition не трогает
            score.TokensUsed = (score.TokensUsed ?? 0) + tk.Total;
            score.DeepStatus = "done";
            score.CustomerContextAppliedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            _log.LogInformation(
                "Tender {Id}: customer context applied → done (overall={Overall})",
                tenderId, score.OverallScore);
        }

        private async Task ProcessAsync(
            Tender tender,
            TenderScore score,
            CustomerProfileStats? customerStats,
            bool customerNumbersReady,
            bool hasActivePro)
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
                // Транспортный сбой (zakupki недоступен/таймаут) — это НЕ «нечего
                // анализировать». Возвращаем в очередь (DeepStatus=null): пикер
                // переподхватит на следующем тике, когда источник оживёт. Иначе
                // временное падение zakupki навсегда хоронит тендер в 'skipped'.
                _log.LogWarning(ex, "Tender {Id}: documents page fetch failed — requeue {Url}", tender.Id, docsUrl);
                score.DeepStatus = null;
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

            // 8. Лимит на число файлов, скачивание и извлечение текста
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

            // Fingerprint храним для детекта изменений (кросс-тендерный кэш убран).
            score.AttachmentsFingerprint =
                AttachmentsFingerprintCalculator.Compute(attachments.Select(a => a.FileHash));

            // 10. Budget guard перед дорогим документным проходом (состояние-1).
            var budget = await _usageTracker.CheckBudgetAsync();
            if (budget.Exceeded)
            {
                score.DeepStatus = "failed_budget";
                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogWarning(
                    "Tender {Id}: daily budget exceeded ({Cost:F2} ₽ / {Budget:F2} ₽), deferred",
                    tender.Id, budget.CurrentCostRub, budget.BudgetRub);
                return;
            }

            // ===== СОСТОЯНИЕ-1: сухой анализ по документам, БЕЗ заказчика (виден Free) =====
            var preliminary = await _gpt.DeepAnalyze(tender, documentsText, customerStats: null);
            if (preliminary == null)
            {
                score.DeepStatus = "failed";
                await _db.SaveChangesAsync();
                await CleanupAttachmentsAsync(attachments);
                _log.LogWarning("Tender {Id}: state-1 DeepAnalyze returned null", tender.Id);
                return;
            }
            DeepAnalysisAggregator.FillAggregates(preliminary);

            var t1 = SplitTokens(preliminary);
            await _usageTracker.RecordUsageAsync(t1.In, t1.Out);

            // Free-поля (customer-free балл + короткое «почему») + глубокие поля
            // как предварительные. Description — тоже Free, состояние-2 его не трогает.
            score.Profitability = preliminary.Scores?.Profitability?.Total ?? score.Profitability;
            score.Competition = preliminary.Scores?.Competition?.Total ?? score.Competition;
            score.Description = preliminary.Description;
            ApplyDeepFields(score, preliminary, customerAware: false);
            score.TokensUsed = t1.Total;
            score.DeepAnalyzedAt = DateTime.UtcNow;
            score.DeepStatus = "preliminary";
            // Rerun (forceReanalyze): старый customer-aware итог строился от прежнего
            // preliminary — он невалиден, сбрасываем вместе с маркером провенанса.
            score.CustomerContextAppliedAt = null;
            score.CustomerAwareOverallScore = null;
            await _db.SaveChangesAsync();

            // ===== СОСТОЯНИЕ-2: учёт заказчика (PRO). Только при готовых числах + PRO. =====
            if (customerNumbersReady && hasActivePro && customerStats != null)
            {
                var preliminaryJson = JsonSerializer.Serialize(new
                {
                    summary = preliminary.Summary,
                    confidence = preliminary.Confidence,
                    scores = preliminary.Scores,
                    risks = preliminary.Risks,
                    technicalRequirements = preliminary.TechnicalRequirements,
                    requirementsForBidder = preliminary.RequirementsForBidder
                }, JsonOpts);

                var combinedAnalysis = await _gpt.CombineWithCustomer(tender, preliminaryJson, customerStats);
                if (combinedAnalysis != null)
                {
                    DeepAnalysisAggregator.ApplyCustomerStats(combinedAnalysis, customerStats);
                    DeepAnalysisAggregator.FillAggregates(combinedAnalysis);

                    var t2 = SplitTokens(combinedAnalysis);
                    await _usageTracker.RecordUsageAsync(t2.In, t2.Out);

                    // PRO / customer-aware поля. Profitability/Competition НЕ трогаем —
                    // Free-балл остаётся customer-free.
                    ApplyDeepFields(score, combinedAnalysis, customerAware: true);
                    score.TokensUsed = (score.TokensUsed ?? 0) + t2.Total;
                    score.DeepStatus = "done";
                    score.CustomerContextAppliedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                }
                else
                {
                    _log.LogWarning(
                        "Tender {Id}: CombineWithCustomer returned null, staying preliminary", tender.Id);
                }
            }
            else if (!customerNumbersReady)
            {
                _log.LogInformation(
                    "Tender {Id}: preliminary done, waiting for customer numbers (inn={Inn})",
                    tender.Id, NormalizeInn(tender.Customer?.Inn));
            }

            // 12. Чистим S3 и помечаем attachments soft-deleted
            await CleanupAttachmentsAsync(attachments);

            _log.LogInformation(
                "Tender {Id}: analysis {Status} (profitability={Prof}, overall={Overall}, tokens={Tokens})",
                tender.Id, score.DeepStatus, score.Profitability, score.OverallScore, score.TokensUsed);
        }

        // Пишет в TenderScore «глубокие» поля из DTO. НЕ трогает Profitability/
        // Competition/Description — это Free-поля, заполняемые только состоянием-1.
        // customerAware: какому состоянию принадлежит итог. Каждое состояние пишет
        // ТОЛЬКО свой stage-балл (поле другого состояния не трогает) + effective
        // OverallScore — его API подменяет по тарифу.
        private void ApplyDeepFields(TenderScore score, DeepAnalysisDTO a, bool customerAware)
        {
            score.Summary = a.Summary;
            score.OverallScore = a.OverallScore;
            if (customerAware)
                score.CustomerAwareOverallScore = a.OverallScore;
            else
                score.TenderOnlyOverallScore = a.OverallScore;
            score.Recommendation = a.Recommendation;
            score.Confidence = a.Confidence;
            score.ScoreBreakdown = a.Scores != null
                ? JsonSerializer.Serialize(a.Scores, JsonOpts) : null;
            score.TechnicalRequirements = a.TechnicalRequirements != null
                ? JsonSerializer.Serialize(a.TechnicalRequirements, JsonOpts) : null;
            score.Risks = a.Risks != null
                ? JsonSerializer.Serialize(a.Risks, JsonOpts) : null;
            score.RequirementsForBidder = a.RequirementsForBidder != null
                ? JsonSerializer.Serialize(a.RequirementsForBidder, JsonOpts) : null;
        }

        // Расход токенов. Если split null — восстанавливаем из total пропорцией
        // ~85/15 (большой документный input + короткий JSON output).
        private static (int In, int Out, int Total) SplitTokens(DeepAnalysisDTO a)
        {
            var total = a.TokensUsed ?? ((a.TokensIn ?? 0) + (a.TokensOut ?? 0));
            var tokensIn = a.TokensIn ?? (int)(total * 0.85);
            var tokensOut = a.TokensOut ?? (total - tokensIn);
            return (tokensIn, tokensOut, total);
        }

        private static DateTime? Latest(DateTime? a, DateTime? b)
            => !a.HasValue ? b : !b.HasValue ? a : (a.Value > b.Value ? a : b);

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

        // Готовы ли ЧИСЛА заказчика (детерминированный gate для состояния-2).
        // Портрет (AiSummary) сюда не входит — он подаётся best-effort в combine.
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
            // состояние-2 запустится по пустому baseline заказчика.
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
