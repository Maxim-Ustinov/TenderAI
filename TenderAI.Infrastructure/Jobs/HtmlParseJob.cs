using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;

namespace TenderAI.Infrastructure.Jobs
{
    public class HtmlParseJob
    {
        private readonly ILogger<HtmlParseJob> _logger;
        private readonly AppDbContext _db;
        private readonly HttpClient _httpClient;
        private readonly HtmlParser _htmlParser;

        public HtmlParseJob(
            ILogger<HtmlParseJob> logger,
            AppDbContext db,
            HttpClient httpClient,
            HtmlParser htmlParser)
        {
            _logger = logger;
            _db = db;
            _httpClient = httpClient;
            _htmlParser = htmlParser;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 600)]
        public async Task Run()
        {
            var cutoff = DateTime.UtcNow.AddDays(-2);
            var tenders = await _db.Tenders
                .Where(t => t.Url != null
                     && t.PublishedAt > cutoff
                     && (t.Customer == null
                         || t.Customer.Email == null
                         || t.Customer.PhoneNumber == null
                         || t.RegionCode == null
                         || t.TenderProcedure == null
                         || t.TenderProcedure.ApplicationDeadline == null))
                .Take(30)
                .ToListAsync();

            if (!tenders.Any())
            {
                _logger.LogInformation("No tenders to parse");
                return;
            }

            int parsed = 0;
            foreach (var tender in tenders)
            {
                try
                {
                    var html = await _httpClient.GetStringAsync(tender.Url);
                    _htmlParser.EnrichTender(tender, html);
                    parsed++;
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e, "Failed to parse HTML for tender {Id} ({Url})",
                        tender.Id, tender.Url);
                }

                await Task.Delay(500);
            }

            await _db.SaveChangesAsync();
            _logger.LogInformation("Parsed {Parsed} of {Total} tenders", parsed, tenders.Count);
        }
    }
}
