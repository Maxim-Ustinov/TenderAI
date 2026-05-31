using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring job: раз в 30 минут собирает eligible тендеры
    // и ставит DeepAnalysisJob в очередь Hangfire.
    // Этот подход надёжнее чем enqueue из RssParser — пропущенные тендеры
    // (из-за рестарта бэка, бага) подтянутся при следующем тике.
    public class DeepAnalysisEnqueueJob
    {
        private readonly ILogger<DeepAnalysisEnqueueJob> _log;
        private readonly AppDbContext _db;
        private readonly int _minProfitability;
        private readonly int _batchSize;
        private readonly int _maxTenderAgeDays;

        public DeepAnalysisEnqueueJob(
            ILogger<DeepAnalysisEnqueueJob> log,
            AppDbContext db,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _minProfitability = config.GetValue<int?>("DeepAnalysis:MinProfitability") ?? 50;
            _batchSize = config.GetValue<int?>("DeepAnalysis:EnqueueBatchSize") ?? 30;
            _maxTenderAgeDays = config.GetValue<int?>("DeepAnalysis:MaxTenderAgeDays") ?? 30;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 120)]
        public async Task Run()
        {
            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));

            if (!hasActivePro)
            {
                _log.LogDebug("DeepAnalysisEnqueueJob: no active PRO users, skipping");
                return;
            }

            var ageCutoff = DateTime.UtcNow.AddDays(-_maxTenderAgeDays);

            // Тендеры готовые к глубокому анализу:
            //  - есть TenderScore с Profitability >= MinProfitability
            //  - DeepStatus ещё не выставлен (null), был отложен по бюджету (failed_budget),
            //    либо ждёт статистику заказчика (waiting_customer_stats)
            //  - тендер не старше N дней
            var ids = await _db.TenderScores
                .Where(s => (s.DeepStatus == null
                            || s.DeepStatus == "failed_budget"
                            || s.DeepStatus == "waiting_customer_stats")
                            && s.Profitability >= _minProfitability
                            && s.Tender!.PublishedAt > ageCutoff)
                .OrderByDescending(s => s.Tender!.PublishedAt)
                .Take(_batchSize)
                .Select(s => s.TenderId)
                .ToListAsync();

            if (ids.Count == 0)
            {
                _log.LogDebug("DeepAnalysisEnqueueJob: nothing to enqueue");
                return;
            }

            // Помечаем pending сразу, чтобы между тиками не enqueue'ить дубли
            await _db.TenderScores
                .Where(s => ids.Contains(s.TenderId))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeepStatus, "pending"));

            foreach (var id in ids)
                BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(id));

            _log.LogInformation("DeepAnalysisEnqueueJob: enqueued {Count} tenders", ids.Count);
        }
    }
}
