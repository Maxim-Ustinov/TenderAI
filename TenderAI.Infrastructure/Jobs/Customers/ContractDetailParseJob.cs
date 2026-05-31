using Hangfire;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring job, дополняет лёгкие Contract'ы из Блока 3.1 детальными
    // полями: SupplierInn, SupplierName, OkpdCode, InitialPrice (через
    // look-up в Tenders или backup-парсинг страницы поиска), SavingsPercent.
    //
    // Подход:
    //   - Take(BatchSize=30) контрактов с DetailsParsedAt == null
    //   - Для каждого: 2 HTTP-запроса детальных страниц (44 или 223)
    //   - InitialPrice look-up:
    //       1. Tenders по ExternalId = TenderRegNumber — основной путь
    //       2. Backup: extendedsearch?searchString={regNumber} через
    //          GoszakupkiSearchCardParser — если родительский Tender не в БД
    //   - DetailsParsedAt = now всем, у кого удалось скачать нужные страницы
    //     (даже если ничего не извлекли), иначе зациклимся на непарсящихся DOM.
    //     При transport failure оставляем null, чтобы повторить позже.
    public class ContractDetailParseJob
    {
        private const string InitialPriceLookupParserName = "Goszakupki.ContractDetail.InitialPriceLookup";

        private readonly HttpClient _httpClient;
        private readonly AppDbContext _db;
        private readonly Contract44DetailParser _parser44;
        private readonly Contract223DetailParser _parser223;
        private readonly GoszakupkiSearchCardParser _searchParser;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _snapshots;
        private readonly IConfiguration _config;
        private readonly ILogger<ContractDetailParseJob> _logger;

        public ContractDetailParseJob(
            HttpClient httpClient,
            AppDbContext db,
            Contract44DetailParser parser44,
            Contract223DetailParser parser223,
            GoszakupkiSearchCardParser searchParser,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore snapshots,
            IConfiguration config,
            ILogger<ContractDetailParseJob> logger)
        {
            _httpClient = httpClient;
            _db = db;
            _parser44 = parser44;
            _parser223 = parser223;
            _searchParser = searchParser;
            _parserHealth = parserHealth;
            _snapshots = snapshots;
            _config = config;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1800)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run()
        {
            var batchSize = Math.Clamp(_config.GetValue<int?>("ContractDetail:BatchSize") ?? 30, 1, 200);
            var delayMs = Math.Max(0, _config.GetValue<int?>("ContractDetail:DelayBetweenRequestsMs") ?? 2000);

            var contracts = await _db.Contracts
                .Where(c => c.DetailsParsedAt == null)
                .OrderBy(c => c.CreatedAt)
                .Take(batchSize)
                .ToListAsync();
            if (contracts.Count == 0) return;

            var enriched = 0;
            var processedContracts = new List<Contract>();
            foreach (var contract in contracts)
            {
                var detailsFetched = false;
                try
                {
                    if (contract.LawType == 44)
                        detailsFetched = await EnrichContract44(contract, delayMs);
                    else if (contract.LawType == 223)
                        detailsFetched = await EnrichContract223(contract, delayMs);
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e,
                        "ContractDetailParseJob: enrich failed for {Id} (law={Law})",
                        contract.RegistryNumber, contract.LawType);
                }

                if (!detailsFetched)
                {
                    _logger.LogInformation(
                        "ContractDetailParseJob: defer details retry for {RegNumber} (law={Law})",
                        contract.RegistryNumber,
                        contract.LawType);
                    continue;
                }

                // Look-up InitialPrice если нашли TenderRegNumber.
                if (!string.IsNullOrWhiteSpace(contract.RegistryNumber))
                    await TryFillInitialPrice(contract, delayMs);

                contract.SavingsPercent = ComputeSavingsPercent(contract.InitialPrice, contract.FinalPrice);
                contract.DetailsParsedAt = DateTime.UtcNow;
                contract.UpdatedAt = DateTime.UtcNow;
                processedContracts.Add(contract);
                enriched++;
            }

            await _db.SaveChangesAsync();
            _logger.LogInformation(
                "ContractDetailParseJob: processed {Enriched}/{Total}", enriched, contracts.Count);

            // Триггерим recalc статистики для каждого затронутого ИНН.
            // Дёшево: только числовые агрегаты в памяти, без HTTP/LLM.
            // Hangfire дедуп не делает — на шторме обновлений могут наслаиваться,
            // но recalc идемпотентен и копеечный (~мс), так что норм.
            foreach (var inn in processedContracts
                         .Select(c => c.CustomerInn)
                         .Where(i => !string.IsNullOrWhiteSpace(i))
                         .Distinct())
            {
                BackgroundJob.Enqueue<CustomerStatsRecalcJob>(j => j.Run(inn));
            }
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1800)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task RunProcurementMethodBackfill()
        {
            var batchSize = Math.Clamp(
                _config.GetValue<int?>("ContractDetail:ProcurementMethodBackfillBatchSize") ?? 50,
                1,
                200);
            var delayMs = Math.Max(0, _config.GetValue<int?>("ContractDetail:DelayBetweenRequestsMs") ?? 2000);
            var retryMinutes = Math.Max(1,
                _config.GetValue<int?>("ContractDetail:ProcurementMethodBackfillRetryMinutes") ?? 60);
            var retryBefore = DateTime.UtcNow.AddMinutes(-retryMinutes);

            var contracts = await _db.Contracts
                .Where(c => c.DetailsParsedAt != null)
                .Where(c => c.ProcurementMethod == null || c.ProcurementMethod == "")
                .Where(c => c.UpdatedAt == null || c.UpdatedAt < retryBefore)
                .OrderBy(c => c.UpdatedAt ?? c.DetailsParsedAt ?? c.CreatedAt)
                .Take(batchSize)
                .ToListAsync();
            if (contracts.Count == 0) return;

            var processed = 0;
            var filled = 0;
            var affectedInns = new HashSet<string>();
            foreach (var contract in contracts)
            {
                var methodFilled = false;
                try
                {
                    methodFilled = contract.LawType switch
                    {
                        44 => await BackfillProcurementMethod44(contract),
                        223 => await BackfillProcurementMethod223(contract),
                        _ => false
                    };
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e,
                        "ContractDetailParseJob: procurement method backfill failed for {RegNumber} (law={Law})",
                        contract.RegistryNumber,
                        contract.LawType);
                }

                contract.UpdatedAt = DateTime.UtcNow;
                processed++;

                if (methodFilled)
                {
                    filled++;
                    if (!string.IsNullOrWhiteSpace(contract.CustomerInn))
                        affectedInns.Add(contract.CustomerInn);
                }

                if (delayMs > 0)
                    await Task.Delay(delayMs);
            }

            await _db.SaveChangesAsync();

            foreach (var inn in affectedInns)
                BackgroundJob.Enqueue<CustomerStatsRecalcJob>(j => j.Run(inn));

            _logger.LogInformation(
                "ContractDetailParseJob: procurement method backfill processed={Processed}, filled={Filled}",
                processed,
                filled);
        }

        private async Task<bool> BackfillProcurementMethod44(Contract contract)
        {
            var commonUrl = Contract44DetailParser.BuildCommonInfoUrl(contract.RegistryNumber);
            var commonFetch = await Fetch(commonUrl, contract, Contract44DetailParser.ParserNameCommon);
            if (commonFetch.TransportFailed || commonFetch.Html == null) return false;

            var commonResult = _parser44.ParseCommonInfo(commonFetch.Html, commonUrl);
            await ReportAndSnapshot(commonResult, commonFetch.Html);

            var method = commonResult.Item?.ProcurementMethod;
            if (string.IsNullOrWhiteSpace(method)) return false;

            contract.ProcurementMethod = method;
            return true;
        }

        private async Task<bool> BackfillProcurementMethod223(Contract contract)
        {
            if (string.IsNullOrWhiteSpace(contract.SourceInternalId))
                return false;

            var infoUrl = Contract223DetailParser.BuildContractInfoUrl(contract.SourceInternalId);
            var infoFetch = await Fetch(infoUrl, contract, Contract223DetailParser.ParserNameContract);
            if (infoFetch.TransportFailed || infoFetch.Html == null) return false;

            var infoResult = _parser223.ParseContractInfo(infoFetch.Html, infoUrl);
            await ReportAndSnapshot(infoResult, infoFetch.Html);

            var method = infoResult.Item?.ProcurementMethod;
            if (string.IsNullOrWhiteSpace(method)) return false;

            contract.ProcurementMethod = method;
            return true;
        }

        private async Task<bool> EnrichContract44(Contract contract, int delayMs)
        {
            var commonUrl = Contract44DetailParser.BuildCommonInfoUrl(contract.RegistryNumber);
            var commonFetch = await Fetch(commonUrl, contract, Contract44DetailParser.ParserNameCommon);
            if (commonFetch.TransportFailed) return false;
            if (commonFetch.Html != null)
            {
                var commonResult = _parser44.ParseCommonInfo(commonFetch.Html, commonUrl);
                await ReportAndSnapshot(commonResult, commonFetch.Html);

                if (commonResult.Item != null)
                {
                    contract.SupplierInn ??= commonResult.Item.SupplierInn;
                    contract.SupplierName ??= commonResult.Item.SupplierName;
                    contract.TenderRegNumber ??= commonResult.Item.TenderRegNumber;
                    contract.ProcurementMethod ??= commonResult.Item.ProcurementMethod;
                    if (commonResult.Item.ExecutionStartAt.HasValue)
                        contract.ExecutionStartAt = commonResult.Item.ExecutionStartAt;
                    if (commonResult.Item.ExecutionEndAt.HasValue)
                        contract.ExecutionEndAt = commonResult.Item.ExecutionEndAt;
                    if (commonResult.Item.IsSmp) contract.IsSmp = true;
                }
            }

            if (delayMs > 0) await Task.Delay(delayMs);

            var paymentUrl = Contract44DetailParser.BuildPaymentInfoUrl(contract.RegistryNumber);
            var paymentFetch = await Fetch(paymentUrl, contract, Contract44DetailParser.ParserNamePayment);
            if (paymentFetch.TransportFailed) return false;
            if (paymentFetch.Html != null)
            {
                var paymentResult = _parser44.ParsePaymentInfo(paymentFetch.Html, paymentUrl);
                await ReportAndSnapshot(paymentResult, paymentFetch.Html);

                if (paymentResult.Item != null)
                {
                    contract.OkpdCode ??= paymentResult.Item.OkpdCode;
                    contract.OkpdName ??= paymentResult.Item.OkpdName;
                }
            }
            return true;
        }

        private async Task<bool> EnrichContract223(Contract contract, int delayMs)
        {
            if (string.IsNullOrWhiteSpace(contract.SourceInternalId))
            {
                // 223 без internal id не даст детальной страницы — нечего парсить.
                return true;
            }

            var infoUrl = Contract223DetailParser.BuildContractInfoUrl(contract.SourceInternalId);
            var infoFetch = await Fetch(infoUrl, contract, Contract223DetailParser.ParserNameContract);
            if (infoFetch.TransportFailed) return false;
            if (infoFetch.Html != null)
            {
                var infoResult = _parser223.ParseContractInfo(infoFetch.Html, infoUrl);
                await ReportAndSnapshot(infoResult, infoFetch.Html);

                if (infoResult.Item != null)
                {
                    contract.TenderRegNumber ??= infoResult.Item.TenderRegNumber;
                    contract.ProcurementMethod ??= infoResult.Item.ProcurementMethod;
                    if (infoResult.Item.ExecutionStartAt.HasValue)
                        contract.ExecutionStartAt = infoResult.Item.ExecutionStartAt;
                    if (infoResult.Item.ExecutionEndAt.HasValue)
                        contract.ExecutionEndAt = infoResult.Item.ExecutionEndAt;
                    if (infoResult.Item.IsSmp) contract.IsSmp = true;
                }
            }

            if (delayMs > 0) await Task.Delay(delayMs);

            var subjectUrl = Contract223DetailParser.BuildContractSubjectUrl(contract.SourceInternalId);
            var subjectFetch = await Fetch(subjectUrl, contract, Contract223DetailParser.ParserNameSubject);
            if (subjectFetch.TransportFailed) return false;
            if (subjectFetch.Html != null)
            {
                var subjectResult = _parser223.ParseContractSubject(subjectFetch.Html, subjectUrl);
                await ReportAndSnapshot(subjectResult, subjectFetch.Html);

                if (subjectResult.Item != null)
                {
                    contract.OkpdCode ??= subjectResult.Item.OkpdCode;
                    contract.OkpdName ??= subjectResult.Item.OkpdName;
                }
            }
            return true;
        }

        // Look-up InitialPrice:
        //   1. Tenders по ExternalId = TenderRegNumber — cheap.
        //   2. Backup: extendedsearch?searchString={regNumber} → парсинг карточки.
        // Если ничего не нашли — InitialPrice остаётся null.
        private async Task TryFillInitialPrice(Contract contract, int delayMs)
        {
            if (contract.InitialPrice.HasValue) return;
            if (string.IsNullOrWhiteSpace(contract.TenderRegNumber)) return;

            var regNumber = contract.TenderRegNumber;
            var local = await _db.Tenders
                .AsNoTracking()
                .Where(t => t.ExternalId == regNumber)
                .Select(t => t.ContractPrice != null ? t.ContractPrice.StartPrice : null)
                .FirstOrDefaultAsync();
            if (local.HasValue)
            {
                contract.InitialPrice = local;
                return;
            }

            // Backup: ищем тендер на zakupki через поисковую страницу.
            // GoszakupkiSearchCardParser уже умеет извлекать ContractPrice.StartPrice
            // из карточки результатов.
            if (delayMs > 0) await Task.Delay(delayMs);

            var searchUrl = BuildExtendedSearchUrl(regNumber);
            var fetch = await Fetch(searchUrl, contract, InitialPriceLookupParserName);
            if (fetch.TransportFailed || string.IsNullOrWhiteSpace(fetch.Html))
                return;

            var hdoc = new HtmlDocument();
            hdoc.LoadHtml(fetch.Html);
            var tenders = _searchParser.ParseDocument(hdoc);
            var match = tenders.FirstOrDefault(t => t.ExternalId == regNumber)
                        ?? tenders.FirstOrDefault();
            if (match?.ContractPrice?.StartPrice is decimal price)
            {
                contract.InitialPrice = price;
                _parserHealth.Report(new ParseResult<object>
                {
                    Success = true,
                    ParserName = InitialPriceLookupParserName,
                    SourceUrl = searchUrl,
                    FieldsExtracted = ["InitialPrice"]
                });
                return;
            }

            _parserHealth.Report(new ParseResult<object>
            {
                Success = false,
                ParserName = InitialPriceLookupParserName,
                SourceUrl = searchUrl,
                FailureCategory = ParseFailureCategory.Semantic,
                FieldsMissing = ["InitialPrice"],
                Issues =
                [
                    new ParseIssue
                    {
                        Field = "InitialPrice",
                        Severity = ParseIssueSeverity.Warning,
                        Message = "InitialPrice not found in extendedsearch backup lookup",
                        RawValue = regNumber
                    }
                ]
            });
        }

        private static string BuildExtendedSearchUrl(string regNumber)
        {
            return "https://zakupki.gov.ru/epz/order/extendedsearch/results.html"
                   + $"?searchString={Uri.EscapeDataString(regNumber)}"
                   + "&fz44=on&fz223=on&af=on&ca=on&pc=on&pa=on"
                   + "&recordsPerPage=_10";
        }

        private static decimal? ComputeSavingsPercent(decimal? initial, decimal? final)
        {
            if (!initial.HasValue || !final.HasValue) return null;
            if (initial.Value <= 0) return null;
            var pct = (initial.Value - final.Value) / initial.Value * 100m;
            return Math.Round(pct, 2);
        }

        private async Task<(string? Html, bool TransportFailed)> Fetch(string url, Contract contract, string parserName)
        {
            try
            {
                return (await _httpClient.GetStringAsync(url), false);
            }
            catch (Exception e)
            {
                _parserHealth.Report(new ParseResult<object>
                {
                    Success = false,
                    ParserName = parserName,
                    SourceUrl = url,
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
                _logger.LogWarning(e,
                    "ContractDetailParseJob fetch failed for {RegNumber} ({Url})",
                    contract.RegistryNumber, url);
                return (null, true);
            }
        }

        private async Task ReportAndSnapshot<T>(ParseResult<T> result, string html)
        {
            if (!result.Success)
            {
                result.RawHtmlSnapshotPath = await _snapshots.SaveAsync(
                    result.ParserName,
                    result.SourceUrl,
                    html,
                    result.FailureCategory.ToString().ToLowerInvariant(),
                    result.Issues);
            }
            _parserHealth.Report(result);
        }
    }
}
