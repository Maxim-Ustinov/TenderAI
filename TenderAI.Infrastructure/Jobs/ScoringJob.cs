using TenderAI.Core.Entities;
using TenderAI.Core.Services;
using TenderAI.Infrastructure.Database;
using Microsoft.Extensions.Logging;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace TenderAI.Infrastructure.Jobs
{
    public class ScoringJob
    {
        private readonly ILogger<ScoringJob> _logger;
        private readonly AppDbContext _db;
        private readonly TenderAnalysisGptService _gptService;

        public ScoringJob(ILogger<ScoringJob> logger, AppDbContext db, TenderAnalysisGptService gptService)
        {
            _logger = logger;
            _db = db;
            _gptService = gptService;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 600)]
        public async Task Run()
        {
            var newScores = new List<TenderScore>();
            var unscored = await _db.Tenders
                .Where(t => t.Title != null
                   && !_db.TenderScores.Any(s => s.TenderId == t.Id))
                .OrderBy(t => t.PublishedAt)
                .Take(50)
                .ToListAsync();
            foreach (var tender in unscored)
            {
                var score = await _gptService.ScoreTender(tender);
                if (score == null) continue;
                newScores.Add(score);
            }
            _db.TenderScores.AddRange(newScores);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Scored {Count} of {Total} tenders", newScores.Count, unscored.Count);
        }
    }
}
