using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    public class HtmlParseJob
    {
        private readonly ILogger<HtmlParseJob> _logger;
        private readonly AppDbContext _db;
        private readonly HttpClient _httpClient;
        private readonly GoszakupkiParser _htmlParser;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _parserSnapshots;

        public HtmlParseJob(
            ILogger<HtmlParseJob> logger,
            AppDbContext db,
            HttpClient httpClient,
            GoszakupkiParser htmlParser,
            IRawHtmlStore rawHtmlStore,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore parserSnapshots)
        {
            _logger = logger;
            _db = db;
            _httpClient = httpClient;
            _htmlParser = htmlParser;
            _rawHtmlStore = rawHtmlStore;
            _parserHealth = parserHealth;
            _parserSnapshots = parserSnapshots;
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
            var customerInnsToSync = new HashSet<string>();
            foreach (var tender in tenders)
            {
                string html;
                try
                {
                    html = await _httpClient.GetStringAsync(tender.Url);
                }
                catch (Exception e)
                {
                    _parserHealth.Report(new ParseResult<Tender>
                    {
                        Success = false,
                        ParserName = "GoszakupkiParser.EnrichTender",
                        SourceUrl = tender.Url!,
                        FailureCategory = ParseFailureCategory.Transport,
                        FieldsMissing = ["HtmlPage"],
                        Issues =
                        [
                            new ParseIssue
                            {
                                Field = "HtmlPage",
                                Severity = ParseIssueSeverity.Error,
                                Message = e.Message,
                                RawValue = e.GetType().Name
                            }
                        ]
                    });

                    _logger.LogWarning(e, "Failed to fetch HTML for tender {Id} ({Url})",
                        tender.Id, tender.Url);
                    await Task.Delay(500);
                    continue;
                }

                await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                    Source: "html-parse",
                    Url: tender.Url!,
                    Html: html,
                    TenderId: tender.Id,
                    ExternalId: tender.ExternalId,
                    LawType: tender.LawType));

                try
                {
                    _htmlParser.EnrichTender(tender, html);
                    if (!string.IsNullOrWhiteSpace(tender.Customer?.Inn))
                        customerInnsToSync.Add(tender.Customer.Inn);

                    parsed++;
                    var tenderCoverage = ParseCoverage.FromTender(tender);
                    coverage.Add(tenderCoverage);
                    var result = BuildCoverageResult(tender, tenderCoverage);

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

                        result.Success = false;
                        result.FailureCategory = ParseFailureCategory.Structural;
                        result.RawHtmlSnapshotPath = await _parserSnapshots.SaveAsync(
                            "GoszakupkiParser.EnrichTender",
                            tender.Url!,
                            html,
                            "low-essential-coverage",
                            result.Issues);
                    }

                    _parserHealth.Report(result);
                }
                catch (Exception e)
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

                    var issue = new ParseIssue
                    {
                        Field = "HtmlPage",
                        Severity = ParseIssueSeverity.Error,
                        Message = e.Message,
                        RawValue = e.GetType().Name
                    };
                    var snapshotPath = await _parserSnapshots.SaveAsync(
                        "GoszakupkiParser.EnrichTender",
                        tender.Url!,
                        html,
                        "parse-exception",
                        [issue]);
                    _parserHealth.Report(new ParseResult<Tender>
                    {
                        Success = false,
                        ParserName = "GoszakupkiParser.EnrichTender",
                        SourceUrl = tender.Url!,
                        FailureCategory = ParseFailureCategory.Semantic,
                        FieldsMissing = ["HtmlPage"],
                        Issues = [issue],
                        RawHtmlSnapshotPath = snapshotPath
                    });

                    _logger.LogWarning(e, "Failed to parse HTML for tender {Id} ({Url})",
                        tender.Id, tender.Url);
                }

                await Task.Delay(500);
            }

            await _db.SaveChangesAsync();
            foreach (var inn in customerInnsToSync)
                BackgroundJob.Enqueue<UpsertCustomerJob>(j => j.Run(inn));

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

        private static ParseResult<Tender> BuildCoverageResult(Tender tender, TenderParseCoverage coverage)
        {
            var result = new ParseResult<Tender>
            {
                Success = !ParseCoverage.IsLowEssentialCoverage(coverage),
                ParserName = "GoszakupkiParser.EnrichTender",
                SourceUrl = tender.Url!,
                Item = tender,
                FailureCategory = ParseCoverage.IsLowEssentialCoverage(coverage)
                    ? ParseFailureCategory.Structural
                    : ParseFailureCategory.None
            };

            result.MarkField("Region", coverage.RegionFound);
            result.MarkField("Customer", coverage.CustomerFound);
            result.MarkField("Deadline", coverage.DeadlineFound);
            result.MarkField("Contacts", coverage.ContactsFound);

            AddMissingIssue(result, "Region", coverage.RegionFound);
            AddMissingIssue(result, "Customer", coverage.CustomerFound);
            AddMissingIssue(result, "Deadline", coverage.DeadlineFound);
            AddMissingIssue(result, "Contacts", coverage.ContactsFound);

            return result;
        }

        private static void AddMissingIssue(ParseResult<Tender> result, string field, bool found)
        {
            if (found) return;
            result.AddIssue(
                $"{field} was not extracted from tender details page",
                field,
                ParseIssueSeverity.Warning);
        }
    }
}
