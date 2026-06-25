using System.Text.RegularExpressions;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.Jobs;

namespace TenderAI.Infrastructure.Services
{
    // Обратный триггер: заказчик дозрел (числа собраны / появился портрет) →
    // его тендеры в статусе preliminary (или done с устаревшим customer-контекстом)
    // переводим в состояние-2 через дешёвый DeepAnalysisJob.ApplyCustomerContext
    // (без повторного чтения документов).
    public class CustomerAnalysisRequeueService
    {
        private readonly AppDbContext _db;
        private readonly ILogger<CustomerAnalysisRequeueService> _log;

        public CustomerAnalysisRequeueService(
            AppDbContext db,
            ILogger<CustomerAnalysisRequeueService> log)
        {
            _db = db;
            _log = log;
        }

        // customerDataAsOf — момент, на который актуальны данные заказчика
        // (StatsCompletedAt или AiSummaryGeneratedAt). Done-тендеры берём только
        // если их customer-контекст старше этого момента (иначе пересчитывать нечего).
        public async Task EnqueueForCustomerAsync(string? inn, DateTime customerDataAsOf)
        {
            inn = Regex.Replace(inn ?? "", @"\D+", "");
            if (string.IsNullOrEmpty(inn)) return;

            var tenderIds = await _db.TenderScores
                .Where(s =>
                    s.Tender != null
                    && s.Tender.Customer != null
                    && s.Tender.Customer.Inn == inn
                    && (s.DeepStatus == "preliminary"
                        || (s.DeepStatus == "done"
                            && (s.CustomerContextAppliedAt == null
                                || s.CustomerContextAppliedAt < customerDataAsOf))))
                .Select(s => s.TenderId)
                .ToListAsync();

            if (tenderIds.Count == 0) return;

            foreach (var id in tenderIds)
                BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.ApplyCustomerContext(id));

            _log.LogInformation(
                "CustomerAnalysisRequeue: {Count} tenders → state-2 for customer {Inn}",
                tenderIds.Count, inn);
        }

        public async Task InvalidateForCustomerAsync(string? inn)
        {
            inn = Regex.Replace(inn ?? "", @"\D+", "");
            if (string.IsNullOrEmpty(inn)) return;

            var scores = await _db.TenderScores
                .Where(s =>
                    s.Tender != null
                    && s.Tender.Customer != null
                    && s.Tender.Customer.Inn == inn
                    && (s.CustomerAwareOverallScore != null
                        || s.CustomerContextAppliedAt != null
                        || s.DeepStatus == "done"))
                .ToListAsync();

            if (scores.Count == 0) return;

            foreach (var score in scores)
            {
                score.CustomerAwareOverallScore = null;
                score.CustomerContextAppliedAt = null;
                score.OverallScore = score.TenderOnlyOverallScore;
                score.DeepStatus = score.TenderOnlyOverallScore.HasValue ? "preliminary" : null;
            }

            await _db.SaveChangesAsync();

            _log.LogInformation(
                "CustomerAnalysisRequeue: invalidated customer-aware score for {Count} tenders of customer {Inn}",
                scores.Count, inn);
        }
    }
}
