using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring job (раз в 30 минут): ставит в очередь анализ тендеров.
    // Состояние-1 (сухой анализ по документам) идёт для ВСЕХ тендеров — без
    // PRO-гейта и без фильтра по профитабельности (предварительный балл нужен
    // каждому). Состояние-2 (учёт заказчика, PRO) решает уже сам DeepAnalysisJob.
    //
    // Берём тендеры без завершённого анализа: нет TenderScore вовсе, либо статус
    // не финальный (null/failed_budget/legacy waiting_customer_stats). 'preliminary'
    // НЕ берём — его в 'done' переводит обратный триггер (дешёвое состояние-2 без
    // повторного чтения документов), а не полный повторный проход.
    public class DeepAnalysisEnqueueJob
    {
        private readonly ILogger<DeepAnalysisEnqueueJob> _log;
        private readonly AppDbContext _db;
        private readonly int _batchSize;
        private readonly int _maxTenderAgeDays;

        public DeepAnalysisEnqueueJob(
            ILogger<DeepAnalysisEnqueueJob> log,
            AppDbContext db,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _batchSize = config.GetValue<int?>("DeepAnalysis:EnqueueBatchSize") ?? 30;
            _maxTenderAgeDays = config.GetValue<int?>("DeepAnalysis:MaxTenderAgeDays") ?? 30;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 120)]
        public async Task Run()
        {
            var nowUtc = DateTime.UtcNow;
            var ageCutoff = nowUtc.AddDays(-_maxTenderAgeDays);

            var picked = await _db.Tenders
                .Where(t => t.Title != null
                    && t.PublishedAt > ageCutoff
                    && (t.TenderScore == null
                        || t.TenderScore.DeepStatus == null
                        || t.TenderScore.DeepStatus == "failed"
                        || t.TenderScore.DeepStatus == "failed_budget"
                        || t.TenderScore.DeepStatus == "waiting_customer_stats"))
                .WhereActiveForDeepAnalysis(nowUtc)
                .OrderByDescending(t => t.PublishedAt)
                .Take(_batchSize)
                .Select(t => new { t.Id, HasScore = t.TenderScore != null })
                .ToListAsync();

            if (picked.Count == 0)
            {
                _log.LogDebug("DeepAnalysisEnqueueJob: nothing to enqueue");
                return;
            }

            var ids = picked.Select(p => p.Id).ToList();

            // Дедуп: помечаем pending, чтобы между тиками не enqueue'ить дубли
            // (иначе двойное скачивание документов + двойной GPT). Для тендеров
            // без TenderScore создаём строку — её заполнит состояние-1.
            var scoreless = picked.Where(p => !p.HasScore).Select(p => p.Id).ToList();
            if (scoreless.Count > 0)
            {
                _db.TenderScores.AddRange(scoreless.Select(id => new TenderScore
                {
                    Id = Guid.NewGuid(),
                    TenderId = id,
                    CreatedAt = DateTime.UtcNow,
                    DeepStatus = "pending"
                }));
                await _db.SaveChangesAsync();
            }

            await _db.TenderScores
                .Where(s => ids.Contains(s.TenderId) && s.DeepStatus != "pending")
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeepStatus, "pending"));

            foreach (var id in ids)
                BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(id, false));

            _log.LogInformation("DeepAnalysisEnqueueJob: enqueued {Count} tenders", ids.Count);
        }
    }
}
