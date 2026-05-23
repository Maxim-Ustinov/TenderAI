using Hangfire;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Jobs
{
    public class ParserHealthFlushJob
    {
        private readonly IParserHealthMonitor _monitor;
        private readonly AppDbContext _db;
        private readonly ILogger<ParserHealthFlushJob> _logger;

        public ParserHealthFlushJob(
            IParserHealthMonitor monitor,
            AppDbContext db,
            ILogger<ParserHealthFlushJob> logger)
        {
            _monitor = monitor;
            _db = db;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 60)]
        public async Task Run()
        {
            var samples = _monitor.DrainSamples(DateTime.UtcNow);
            if (samples.Count == 0)
                return;

            _db.ParserHealthSamples.AddRange(samples);
            await _db.SaveChangesAsync();
            _logger.LogInformation("ParserHealth: flushed {Count} samples", samples.Count);
        }
    }
}
