using HtmlAgilityPack;
using Hangfire;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;
using Microsoft.Extensions.Logging;

namespace TenderAI.Infrastructure.Jobs
{
    // Orchestrator: дёргает HTML-страницу поиска zakupki.gov.ru → GoszakupkiSearchCardParser → дедуп → SaveChanges.
    // Парсинг HTML-карточек инкапсулирован в GoszakupkiSearchCardParser; job сам ничего не разбирает.
    public class SearchPagesJob
    {
        // ВНИМАНИЕ: recordsPerPage=_10 для dev (экономия GPT-бюджета).
        // Перед продакшн-релизом поднять до _100 — см. CLAUDE.md "Перед деплоем".
        private const string SearchUrlTemplate =
            "https://zakupki.gov.ru/epz/order/extendedsearch/results.html"
            + "?{0}&af=on&ca=on&pc=on&pa=on&recordsPerPage=_10"
            + "&sortBy=UPDATE_DATE&sortDirection=false";

        private readonly HttpClient _httpClient;
        private readonly AppDbContext _db;
        private readonly GoszakupkiSearchCardParser _cardParser;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _parserSnapshots;
        private readonly ILogger<SearchPagesJob> _logger;

        public SearchPagesJob(
            HttpClient httpClient,
            AppDbContext db,
            GoszakupkiSearchCardParser cardParser,
            IRawHtmlStore rawHtmlStore,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore parserSnapshots,
            ILogger<SearchPagesJob> logger)
        {
            _httpClient = httpClient;
            _db = db;
            _cardParser = cardParser;
            _rawHtmlStore = rawHtmlStore;
            _parserHealth = parserHealth;
            _parserSnapshots = parserSnapshots;
            _logger = logger;
        }

        public async Task<List<Tender>> Run()
        {
            var all = new List<Tender>();
            all.AddRange(await FetchAndParse("fz44=on"));
            all.AddRange(await FetchAndParse("fz223=on"));

            if (all.Count == 0)
            {
                _logger.LogWarning("Search returned no tenders for both laws");
                return new List<Tender>();
            }

            var deduped = all.GroupBy(t => t.ExternalId).Select(g => g.First()).ToList();
            var incomingIds = deduped.Select(t => t.ExternalId).ToList();
            var existing = _db.Tenders
                .Where(t => incomingIds.Contains(t.ExternalId))
                .ToDictionary(t => t.ExternalId!);

            var newTenders = new List<Tender>();
            var updatedCount = 0;
            foreach (var t in deduped)
            {
                if (existing.TryGetValue(t.ExternalId!, out var existingTender))
                {
                    if (existingTender.RegionCode == null && t.RegionCode != null)
                    {
                        existingTender.RegionCode = t.RegionCode;
                        existingTender.Customer ??= new Customer();
                        existingTender.Customer.Region ??= t.Customer?.Region;
                        updatedCount++;
                    }

                    // Триггер для UpdateCheckJob: фиксируем что updatedAt сменился
                    if (t.UpdatedAt.HasValue &&
                        (existingTender.UpdatedAt == null || existingTender.UpdatedAt < t.UpdatedAt))
                    {
                        existingTender.UpdatedAt = t.UpdatedAt;
                        existingTender.Stage = t.Stage ?? existingTender.Stage;
                        updatedCount++;
                    }
                }
                else
                {
                    newTenders.Add(t);
                }
            }

            _db.Tenders.AddRange(newTenders);
            await _db.SaveChangesAsync();
            EnqueueCustomerProfiles(newTenders);
            _logger.LogInformation("Search-pages: {New} new, {Updated} updated", newTenders.Count, updatedCount);
            return newTenders;
        }

        private static void EnqueueCustomerProfiles(IEnumerable<Tender> tenders)
        {
            foreach (var inn in tenders
                         .Select(t => t.Customer?.Inn)
                         .Where(i => !string.IsNullOrWhiteSpace(i))
                         .Select(i => i!)
                         .Distinct())
            {
                BackgroundJob.Enqueue<UpsertCustomerJob>(j => j.Run(inn));
            }
        }

        private async Task<List<Tender>> FetchAndParse(string lawQuery)
        {
            var url = string.Format(SearchUrlTemplate, lawQuery);
            string html;
            try
            {
                html = await _httpClient.GetStringAsync(url);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to fetch search page ({LawQuery})", lawQuery);
                _parserHealth.Report(new ParseResult<List<Tender>>
                {
                    Success = false,
                    ParserName = "GoszakupkiSearchCardParser",
                    SourceUrl = url,
                    FailureCategory = ParseFailureCategory.Transport,
                    FieldsMissing = ["SearchPage"],
                    Issues =
                    [
                        new ParseIssue
                        {
                            Field = "SearchPage",
                            Severity = ParseIssueSeverity.Error,
                            Message = e.Message,
                            RawValue = e.GetType().Name
                        }
                    ]
                });
                return new List<Tender>();
            }

            var lawType = lawQuery.Contains("fz223", StringComparison.OrdinalIgnoreCase)
                ? "223-ФЗ"
                : "44-ФЗ";
            await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                Source: "search-pages",
                Url: url,
                Html: html,
                LawType: lawType,
                Reason: lawQuery));

            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var tenders = _cardParser.ParseDocument(doc);
            if (tenders.Count == 0)
            {
                await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                    Source: "search-pages",
                    Url: url,
                    Html: html,
                    LawType: lawType,
                    Reason: "no-search-cards"));

                var snapshotPath = await _parserSnapshots.SaveAsync(
                    "GoszakupkiSearchCardParser",
                    url,
                    html,
                    "no-search-cards",
                    [
                        new ParseIssue
                        {
                            Field = "SearchCards",
                            Severity = ParseIssueSeverity.Error,
                            Message = "Search page contains no registry cards",
                            SelectorXPath = "//div[contains(@class, 'search-registry-entry-block')]"
                        }
                    ]);

                _parserHealth.Report(new ParseResult<List<Tender>>
                {
                    Success = false,
                    ParserName = "GoszakupkiSearchCardParser",
                    SourceUrl = url,
                    FailureCategory = ParseFailureCategory.Structural,
                    FieldsMissing = ["SearchCards"],
                    RawHtmlSnapshotPath = snapshotPath,
                    Issues =
                    [
                        new ParseIssue
                        {
                            Field = "SearchCards",
                            Severity = ParseIssueSeverity.Error,
                            Message = "Search page contains no registry cards",
                            SelectorXPath = "//div[contains(@class, 'search-registry-entry-block')]"
                        }
                    ]
                });
            }
            else
            {
                _parserHealth.Report(new ParseResult<List<Tender>>
                {
                    Success = true,
                    ParserName = "GoszakupkiSearchCardParser",
                    SourceUrl = url,
                    Item = tenders,
                    FieldsExtracted = ["SearchCards", "ExternalId", "Title", "Url"]
                });
            }

            return tenders;
        }
    }
}
