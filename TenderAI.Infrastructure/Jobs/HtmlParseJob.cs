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
        private readonly IRawHtmlStore _rawHtmlStore;

        public HtmlParseJob(
            ILogger<HtmlParseJob> logger,
            AppDbContext db,
            HttpClient httpClient,
            HtmlParser htmlParser,
            IRawHtmlStore rawHtmlStore)
        {
            _logger = logger;
            _db = db;
            _httpClient = httpClient;
            _htmlParser = htmlParser;
            _rawHtmlStore = rawHtmlStore;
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
            var coverage = new ParseCoverageCounter();
            foreach (var tender in tenders)
            {
                string? html = null;
                try
                {
                    html = await _httpClient.GetStringAsync(tender.Url);
                    await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                        Source: "html-parse",
                        Url: tender.Url!,
                        Html: html,
                        TenderId: tender.Id,
                        ExternalId: tender.ExternalId,
                        LawType: tender.LawType));

                    _htmlParser.EnrichTender(tender, html);
                    parsed++;
                    var tenderCoverage = ParseCoverage.FromTender(tender);
                    coverage.Add(tenderCoverage);
                    if (ParseCoverage.IsLowEssentialCoverage(tenderCoverage))
                    {
                        await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                            Source: "html-parse",
                            Url: tender.Url!,
                            Html: html,
                            TenderId: tender.Id,
                            ExternalId: tender.ExternalId,
                            LawType: tender.LawType,
                            Reason: "low-essential-coverage",
                            Tags: ParseCoverage.ToTags(tenderCoverage)));
                    }
                }
                catch (Exception e)
                {
                    if (html != null)
                    {
                        await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                            Source: "html-parse",
                            Url: tender.Url!,
                            Html: html,
                            TenderId: tender.Id,
                            ExternalId: tender.ExternalId,
                            LawType: tender.LawType,
                            Reason: "parse-exception",
                            Tags: new Dictionary<string, string?>
                            {
                                ["exception"] = e.GetType().Name
                            }));
                    }

                    _logger.LogWarning(e, "Failed to parse HTML for tender {Id} ({Url})",
                        tender.Id, tender.Url);
                }

                await Task.Delay(500);
            }

            await _db.SaveChangesAsync();
            _logger.LogInformation("Parsed {Parsed} of {Total} tenders", parsed, tenders.Count);
            _logger.LogInformation(
                "ParseCoverage HtmlParseJob: parsed={Parsed}/{Total}; region={RegionFound}/{CoverageTotal} ({RegionPct:0.0}%); customer={CustomerFound}/{CoverageTotal} ({CustomerPct:0.0}%); deadline={DeadlineFound}/{CoverageTotal} ({DeadlinePct:0.0}%); contacts={ContactsFound}/{CoverageTotal} ({ContactsPct:0.0}%)",
                parsed,
                tenders.Count,
                coverage.RegionFound,
                coverage.Total,
                ParseCoverage.Percent(coverage.RegionFound, coverage.Total),
                coverage.CustomerFound,
                coverage.Total,
                ParseCoverage.Percent(coverage.CustomerFound, coverage.Total),
                coverage.DeadlineFound,
                coverage.Total,
                ParseCoverage.Percent(coverage.DeadlineFound, coverage.Total),
                coverage.ContactsFound,
                coverage.Total,
                ParseCoverage.Percent(coverage.ContactsFound, coverage.Total));
        }
    }
}
