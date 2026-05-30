using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Utils;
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
        private readonly CustomerOrganizationParser _customerOrganizationParser;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _parserSnapshots;

        public HtmlParseJob(
            ILogger<HtmlParseJob> logger,
            AppDbContext db,
            HttpClient httpClient,
            GoszakupkiParser htmlParser,
            CustomerOrganizationParser customerOrganizationParser,
            IRawHtmlStore rawHtmlStore,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore parserSnapshots)
        {
            _logger = logger;
            _db = db;
            _httpClient = httpClient;
            _htmlParser = htmlParser;
            _customerOrganizationParser = customerOrganizationParser;
            _rawHtmlStore = rawHtmlStore;
            _parserHealth = parserHealth;
            _parserSnapshots = parserSnapshots;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 600)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run()
        {
            var now = DateTime.UtcNow;
            var backstop = now.AddDays(-90);    // совсем старые не трогаем (почти всё закрыто)
            var retryAfter = now.AddDays(-1);   // незавершённые перепарсиваем не чаще раза в сутки
            var tenders = await _db.Tenders
                .Include(t => t.FinancialAssurance)
                .Where(t => t.Url != null
                     && t.PublishedAt > backstop
                     // DetailParsedAt — отметка попытки обогащения (аналог LotsParsedAt):
                     // null = ещё не пробовали; старше суток = можно повторить (детальная
                     // страница ЕИС наполняется не сразу). Убирает бесконечный перепарсинг
                     // и снимает прежний костыль «только тендеры за 2 дня».
                     && (t.DetailParsedAt == null || t.DetailParsedAt < retryAfter)
                     && (t.Customer == null
                         || t.Customer.Inn == null
                         || t.Customer.Inn == ""
                         || t.Customer.Email == null
                         || t.Customer.PhoneNumber == null
                         || t.RegionCode == null
                         // Пустой Title: карточки ч.12 ст.93 (ezt20) на странице поиска
                         // не содержат блока «Объект закупки», и search-парсер оставляет
                         // Title=null. Детальный GoszakupkiParser его дотягивает
                         // (tender.Title ??= «Наименование объекта закупки»…), но только
                         // если тендер сюда попадёт — поэтому добавляем в выборку.
                         || t.Title == null
                         || t.Title == ""
                         || t.TenderProcedure == null
                         || t.TenderProcedure.ApplicationDeadline == null))
                .OrderBy(t => t.DetailParsedAt != null)   // никогда не обработанные — первыми
                .ThenBy(t => t.DetailParsedAt)            // затем самые «застоявшиеся»
                .Take(30)
                .ToListAsync();

            if (!tenders.Any())
            {
                _logger.LogInformation("No tenders to parse");
                return;
            }

            _logger.LogInformation(
                "HtmlParseJob: picked {Count} tenders for HTML enrichment; missingInn={MissingInn}",
                tenders.Count,
                tenders.Count(t => string.IsNullOrWhiteSpace(t.Customer?.Inn)));

            int parsed = 0;
            var coverage = new ParseCoverageCounter();
            var customerInnsToSync = new HashSet<string>();
            var parsedTenders = new List<Tender>();
            var index = 0;
            foreach (var tender in tenders)
            {
                index++;
                // Помечаем попытку сразу: даже если фетч/парсинг упадёт, тендер не будет
                // перевыбираться каждые 5 минут (повтор не раньше retryAfter — раз в сутки).
                tender.DetailParsedAt = DateTime.UtcNow;
                string html;
                try
                {
                    _logger.LogInformation(
                        "HtmlParseJob: fetching {Index}/{Total} tender {ExternalId} ({Url})",
                        index,
                        tenders.Count,
                        tender.ExternalId,
                        tender.Url);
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
                    if (string.IsNullOrWhiteSpace(tender.Customer?.Inn))
                        await TryFillCustomerFromOrganizationPage(tender, html);

                    var customerInn = tender.Customer?.Inn;
                    if (InnUtil.IsValid(customerInn))
                        customerInnsToSync.Add(customerInn!);

                    _logger.LogInformation(
                        "HtmlParseJob: enriched {Index}/{Total} tender {ExternalId}; customerInn={CustomerInn}",
                        index,
                        tenders.Count,
                        tender.ExternalId,
                        string.IsNullOrWhiteSpace(tender.Customer?.Inn) ? "<missing>" : tender.Customer.Inn);

                    parsed++;
                    parsedTenders.Add(tender);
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

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException e)
            {
                _logger.LogWarning(e,
                    "HtmlParseJob: concurrent update detected. Falling back to direct Customer tax-id backfill.");
                var recovered = await BackfillCustomerTaxIdsAsync(parsedTenders);
                if (recovered == 0) return;

                _logger.LogInformation(
                    "HtmlParseJob: recovered {Recovered} Customer tax ids after concurrency conflict",
                    recovered);
            }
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

        private async Task<int> BackfillCustomerTaxIdsAsync(IEnumerable<Tender> tenders)
        {
            var recovered = 0;
            foreach (var tender in tenders)
            {
                if (string.IsNullOrWhiteSpace(tender.Customer?.Inn)) continue;

                recovered += await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    update ""Tenders""
                    set ""Customer_Inn"" = {tender.Customer.Inn},
                        ""Customer_Kpp"" = {tender.Customer.Kpp},
                        ""Customer_Ogrn"" = {tender.Customer.Ogrn}
                    where ""Id"" = {tender.Id}
                      and (""Customer_Inn"" is null or ""Customer_Inn"" = '')");
            }

            return recovered;
        }

        private async Task TryFillCustomerFromOrganizationPage(Tender tender, string tenderHtml)
        {
            var orgUrl = _customerOrganizationParser
                .ExtractOrganizationInfoUrls(tenderHtml)
                .FirstOrDefault();
            if (orgUrl == null) return;

            try
            {
                _logger.LogInformation(
                    "HtmlParseJob: fetching organization card for tender {ExternalId} ({Url})",
                    tender.ExternalId,
                    orgUrl);

                var html = await _httpClient.GetStringAsync(orgUrl);
                var result = _customerOrganizationParser.ParseInfoPage(html, orgUrl, expectedInn: null);
                _parserHealth.Report(result);

                if (result.Item == null || !result.Success)
                    return;

                tender.Customer ??= new Customer();
                tender.Customer.Inn ??= result.Item.Inn;
                tender.Customer.Kpp ??= result.Item.Kpp;
                tender.Customer.Ogrn ??= result.Item.Ogrn;
            }
            catch (Exception e)
            {
                _logger.LogWarning(e,
                    "HtmlParseJob: failed to fetch organization card for tender {ExternalId}",
                    tender.ExternalId);
            }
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

            static void AddMissingIssue(ParseResult<Tender> result, string field, bool found)
            {
                if (found) return;
                result.AddIssue(
                    $"{field} was not extracted from tender detail page",
                    field: field,
                    severity: ParseIssueSeverity.Warning);
            }
        }
    }
}
