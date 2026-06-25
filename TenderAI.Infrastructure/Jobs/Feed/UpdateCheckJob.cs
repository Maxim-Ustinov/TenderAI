using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring job (раз в час): проверяет, не обновились ли уже проанализированные тендеры на zakupki.
    //  - Берём батч "done" тендеров за последние N дней, сортируем по DeepAnalyzedAt ASC.
    //  - Для каждого качаем HTML карточки, извлекаем дату "Обновлено".
    //  - Если новая дата > Tender.UpdatedAt → enqueue DeepAnalysisJob с forceReanalyze=true.
    //    Сам job сравнит fingerprint — если файлы те же, GPT не дёрнется.
    public class UpdateCheckJob
    {
        private readonly ILogger<UpdateCheckJob> _log;
        private readonly AppDbContext _db;
        private readonly HttpClient _http;
        private readonly GoszakupkiParser _parser;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly int _batchSize;
        private readonly int _maxTenderAgeDays;
        private readonly int _delayBetweenRequestsMs;

        public UpdateCheckJob(
            ILogger<UpdateCheckJob> log,
            AppDbContext db,
            HttpClient http,
            GoszakupkiParser parser,
            IRawHtmlStore rawHtmlStore,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _http = http;
            _parser = parser;
            _rawHtmlStore = rawHtmlStore;
            _batchSize = config.GetValue<int?>("UpdateCheck:BatchSize") ?? 100;
            _maxTenderAgeDays = config.GetValue<int?>("UpdateCheck:MaxTenderAgeDays") ?? 30;
            _delayBetweenRequestsMs = config.GetValue<int?>("UpdateCheck:DelayBetweenRequestsMs") ?? 500;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1800)]
        public async Task Run()
        {
            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));

            if (!hasActivePro)
            {
                _log.LogDebug("UpdateCheckJob: no active PRO users, skipping deep reanalysis checks");
                return;
            }

            var nowUtc = DateTime.UtcNow;
            var ageCutoff = nowUtc.AddDays(-_maxTenderAgeDays);

            // Берём пары (TenderId, Url, текущий UpdatedAt) для готовых анализов.
            // Сортируем по DeepAnalyzedAt ASC — давно не проверяли смотрим первыми.
            var candidates = await _db.TenderScores
                .Where(s => s.DeepStatus == "done"
                            && s.CustomerAwareOverallScore != null
                            && s.CustomerContextAppliedAt != null
                            && s.Tender!.Url != null
                            && s.Tender.PublishedAt > ageCutoff)
                .WhereTenderActiveForDeepAnalysis(nowUtc)
                .OrderBy(s => s.DeepAnalyzedAt)
                .Take(_batchSize)
                .Select(s => new
                {
                    TenderId = s.TenderId,
                    ExternalId = s.Tender!.ExternalId,
                    LawType = s.Tender.LawType,
                    Url = s.Tender!.Url!,
                    CurrentUpdatedAt = s.Tender.UpdatedAt
                })
                .ToListAsync();

            if (candidates.Count == 0)
            {
                _log.LogDebug("UpdateCheckJob: no candidates");
                return;
            }

            int seeded = 0, unchanged = 0, reanalyzeEnqueued = 0, fetchFailed = 0, noDate = 0;

            foreach (var c in candidates)
            {
                try
                {
                    string html;
                    try { html = await _http.GetStringAsync(c.Url); }
                    catch (Exception ex)
                    {
                        fetchFailed++;
                        _log.LogWarning(ex, "UpdateCheckJob: fetch failed for {Url}", c.Url);
                        continue;
                    }

                    var newUpdatedAt = _parser.ExtractUpdatedAt(html);
                    await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                        Source: "update-check",
                        Url: c.Url,
                        Html: html,
                        TenderId: c.TenderId,
                        ExternalId: c.ExternalId,
                        LawType: c.LawType));

                    if (newUpdatedAt == null)
                    {
                        noDate++;
                        await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                            Source: "update-check",
                            Url: c.Url,
                            Html: html,
                            TenderId: c.TenderId,
                            ExternalId: c.ExternalId,
                            LawType: c.LawType,
                            Reason: "updated-at-not-found"));
                        continue;
                    }

                    // Первая итерация: UpdatedAt был null → просто записываем, ничего не enqueue
                    // (нет базы для сравнения "стало позже / нет").
                    if (c.CurrentUpdatedAt == null)
                    {
                        await _db.Tenders
                            .Where(t => t.Id == c.TenderId)
                            .ExecuteUpdateAsync(t => t.SetProperty(x => x.UpdatedAt, newUpdatedAt));
                        seeded++;
                        continue;
                    }

                    // Дата та же или старее — ничего не делаем
                    if (newUpdatedAt.Value <= c.CurrentUpdatedAt.Value)
                    {
                        unchanged++;
                        continue;
                    }

                    // Дата позже — обновляем и просим переанализ. fingerprint-check внутри job'а
                    // защитит от лишнего GPT-вызова если файлы те же.
                    await _db.Tenders
                        .Where(t => t.Id == c.TenderId)
                        .ExecuteUpdateAsync(t => t.SetProperty(x => x.UpdatedAt, newUpdatedAt));

                    BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(c.TenderId, true));
                    reanalyzeEnqueued++;
                }
                finally
                {
                    if (_delayBetweenRequestsMs > 0)
                        await Task.Delay(_delayBetweenRequestsMs);
                }
            }

            _log.LogInformation(
                "UpdateCheckJob: scanned {N} — seeded={Seeded}, unchanged={Same}, reanalyze={Reanalyze}, fetchFailed={Fail}, noDate={NoDate}",
                candidates.Count, seeded, unchanged, reanalyzeEnqueued, fetchFailed, noDate);
        }
    }
}
