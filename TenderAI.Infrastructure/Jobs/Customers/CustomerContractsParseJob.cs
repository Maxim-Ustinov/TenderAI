using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Utils;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    // On-demand job, парсит реестр контрактов одного заказчика по конкретному
    // закону (44 или 223). Триггерится из UpsertCustomerJob после успешного
    // апсерта профиля заказчика.
    //
    // Стратегия пагинации:
    //   - идём страницами _50 (recordsPerPage), до MaxPagesPerLaw (default 10);
    //   - на каждой странице сравниваем set реестровых номеров с уже известными
    //     в БД через GetExistingRegistryNumbersAsync;
    //   - **если ВСЕ карточки страницы уже известны — break** (incremental sync);
    //   - контракты старше Customer:MaxContractAgeYears (3 года) выбрасываем
    //     до записи (но НЕ прерываем пагинацию — могут быть новые контракты
    //     дальше из-за UPDATE_DATE-сортировки).
    //
    // Что НЕ делаем:
    //   - не лезем на детальные страницы контракта (это Блок 3.2);
    //   - не вычисляем SavingsPercent (без InitialPrice из родительского
    //     тендера это бессмысленно).
    //
    // ContractsSyncedAt: помечаем по факту успешного прохода (transport-ошибка
    // → НЕ помечаем, чтобы координатор подхватил снова через сутки). Отдельные
    // Contracts44SyncedAt/Contracts223SyncedAt двигаются независимо, общий
    // ContractsSyncedAt появляется только когда оба закона успешно проверены.
    public class CustomerContractsParseJob
    {
        private readonly HttpClient _httpClient;
        private readonly IContractRepository _contracts;
        private readonly ICustomerProfileRepository _profiles;
        private readonly Contracts44ListParser _parser44;
        private readonly Contracts223ListParser _parser223;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _snapshots;
        private readonly IConfiguration _config;
        private readonly ILogger<CustomerContractsParseJob> _logger;

        public CustomerContractsParseJob(
            HttpClient httpClient,
            IContractRepository contracts,
            ICustomerProfileRepository profiles,
            Contracts44ListParser parser44,
            Contracts223ListParser parser223,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore snapshots,
            IConfiguration config,
            ILogger<CustomerContractsParseJob> logger)
        {
            _httpClient = httpClient;
            _contracts = contracts;
            _profiles = profiles;
            _parser44 = parser44;
            _parser223 = parser223;
            _parserHealth = parserHealth;
            _snapshots = snapshots;
            _config = config;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1800)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run(string customerInn, int lawType)
        {
            customerInn = NormalizeInn(customerInn);
            if (!InnUtil.IsValid(customerInn) || (lawType != 44 && lawType != 223))
                return;

            // Реестр контрактов/договоров фильтруется по customerIdOrg (ИНН+КПП+ОГРН),
            // не по ИНН. Без КПП/ОГРН валидный фильтр не построить → не дёргаем zakupki
            // вхолостую (иначе вернётся весь реестр): ждём, пока UpsertCustomerJob
            // допарсит профиль организации.
            var profile = await _profiles.GetByInnLightAsync(customerInn);
            if (profile == null
                || string.IsNullOrWhiteSpace(profile.Kpp)
                || string.IsNullOrWhiteSpace(profile.Ogrn))
            {
                _logger.LogWarning(
                    "CustomerContractsParseJob: no KPP/OGRN for inn={Inn} (law={Law}) — skip until org profile parsed",
                    customerInn, lawType);
                return;
            }
            var customerKpp = profile.Kpp;
            var customerOgrn = profile.Ogrn;

            var maxPages = Math.Max(1, _config.GetValue<int?>("Customer:MaxPagesPerLaw") ?? 10);
            var recordsPerPage = Math.Clamp(_config.GetValue<int?>("Customer:RecordsPerPage") ?? 50, 10, 100);
            var maxAgeYears = Math.Max(1, _config.GetValue<int?>("Customer:MaxContractAgeYears") ?? 3);
            var delayMs = Math.Max(0, _config.GetValue<int?>("Customer:DelayBetweenRequestsMs") ?? 2000);

            var ageThreshold = DateTime.UtcNow.AddYears(-maxAgeYears);
            var totalNew = 0;
            var totalUpdatedForStats = 0;

            for (var page = 1; page <= maxPages; page++)
            {
                var url = BuildSearchUrl(customerInn, customerKpp, customerOgrn, lawType, page, recordsPerPage);
                string html;
                try
                {
                    html = await _httpClient.GetStringAsync(url);
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e,
                        "CustomerContractsParseJob: fetch failed (inn={Inn}, law={Law}, page={Page})",
                        customerInn, lawType, page);
                    ReportTransport(lawType, url, e);
                    return;
                }

                var result = lawType == 44
                    ? _parser44.ParseSearchPage(html, url, customerInn)
                    : _parser223.ParseSearchPage(html, url, customerInn);

                if (!result.Success)
                {
                    result.RawHtmlSnapshotPath = await _snapshots.SaveAsync(
                        result.ParserName,
                        url,
                        html,
                        result.FailureCategory.ToString().ToLowerInvariant(),
                        result.Issues);
                    _parserHealth.Report(result);
                    _logger.LogWarning(
                        "CustomerContractsParseJob: parse failed (inn={Inn}, law={Law}, page={Page}, category={Category})",
                        customerInn, lawType, page, result.FailureCategory);

                    // Структурный сбой DOM: помечаем закон «parse_error», но при
                    // этом ВЫСТАВЛЯЕМ SyncedAt = now (закон «обработан, но с ошибкой»).
                    // Иначе SyncedAt остаётся null навсегда → GetStaleActiveInnsAsync
                    // перепарсивает заказчика каждый цикл, а общий ContractsSyncedAt
                    // (min из двух) не выставляется никогда. parse_error разблокирует
                    // baseline (IsLawKnown), а ParserHealth уже получил отчёт о сбое.
                    // Пересчёт enqueue'им и здесь — иначе при падении ОБОИХ законов
                    // stats никогда не финализируется (некому триггерить recalc).
                    await FinalizeLawAsync(customerInn, lawType, "parse_error");
                    BackgroundJob.Enqueue<CustomerStatsRecalcJob>(j => j.Run(customerInn));
                    return;
                }
                _parserHealth.Report(result);

                var parsed = result.Item ?? new List<Contract>();
                if (parsed.Count == 0)
                    break;

                var registryNumbers = parsed.Select(c => c.RegistryNumber).ToHashSet();
                var existingContracts = await _contracts.GetByRegistryNumbersAsync(lawType, registryNumbers);
                var existingByRegistry = existingContracts.ToDictionary(c => c.RegistryNumber);
                var existing = existingByRegistry.Keys.ToHashSet();

                var newOnPage = parsed
                    .Where(c => !existing.Contains(c.RegistryNumber))
                    .Where(c => c.ConcludedAt == null || c.ConcludedAt > ageThreshold)
                    .ToList();
                var existingTouched = new List<Contract>();
                foreach (var incoming in parsed)
                {
                    if (!existingByRegistry.TryGetValue(incoming.RegistryNumber, out var current))
                        continue;

                    if (ApplyListFields(current, incoming))
                        totalUpdatedForStats++;
                    current.LastSyncedAt = DateTime.UtcNow;
                    existingTouched.Add(current);
                }

                if (newOnPage.Count > 0)
                {
                    await _contracts.AddRangeAsync(newOnPage);
                    totalNew += newOnPage.Count;
                }
                if (existingTouched.Count > 0)
                    await _contracts.UpdateRangeAsync(existingTouched);

                // Incremental sync: если все номера на странице уже в БД,
                // нет смысла пагинировать дальше — сортировка по UPDATE_DATE
                // гарантирует, что старее не будет ничего нового.
                if (existing.Count == parsed.Count)
                {
                    _logger.LogInformation(
                        "CustomerContractsParseJob: incremental stop on page {Page} (inn={Inn}, law={Law}, all {Count} known)",
                        page, customerInn, lawType, parsed.Count);
                    break;
                }

                if (delayMs > 0 && page < maxPages)
                    await Task.Delay(delayMs);
            }

            // Успешный проход (transport-ошибка делает return до этой точки):
            // помечаем закон "ok" и двигаем его SyncedAt. ContractsRefreshJob
            // смотрит на эти отметки, чтобы не enqueue'ить заказчика каждые сутки.
            await FinalizeLawAsync(customerInn, lawType, "ok");

            _logger.LogInformation(
                "CustomerContractsParseJob: done (inn={Inn}, law={Law}, new={New}, updated={Updated})",
                customerInn, lawType, totalNew, totalUpdatedForStats);

            // Пересчёт дешёвый и нужен даже при 0 контрактах: тогда создаётся
            // CustomerProfileStats с TotalContracts=0 вместо вечного пустого stats.
            // Также это чинит случаи, когда контракты уже были в БД, а stats ещё нет.
            BackgroundJob.Enqueue<CustomerStatsRecalcJob>(j => j.Run(customerInn));
        }

        private static string BuildSearchUrl(
            string inn, string? kpp, string? ogrn, int lawType, int page, int recordsPerPage)
        {
            return lawType == 44
                ? Contracts44ListParser.BuildSearchUrl(inn, kpp, ogrn, page, recordsPerPage)
                : Contracts223ListParser.BuildSearchUrl(inn, kpp, ogrn, page, recordsPerPage);
        }

        private static bool ApplyListFields(Contract current, Contract incoming)
        {
            var changed = false;

            if (!string.IsNullOrWhiteSpace(incoming.Stage) && current.Stage != incoming.Stage)
            {
                current.Stage = incoming.Stage;
                changed = true;
            }
            if (incoming.FinalPrice.HasValue && current.FinalPrice != incoming.FinalPrice)
            {
                current.FinalPrice = incoming.FinalPrice;
                changed = true;
            }
            if (incoming.ConcludedAt.HasValue && current.ConcludedAt != incoming.ConcludedAt)
            {
                current.ConcludedAt = incoming.ConcludedAt;
                changed = true;
            }
            if (incoming.ExecutionEndAt.HasValue && current.ExecutionEndAt != incoming.ExecutionEndAt)
            {
                current.ExecutionEndAt = incoming.ExecutionEndAt;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(incoming.Url) && current.Url != incoming.Url)
            {
                current.Url = incoming.Url;
            }
            if (!string.IsNullOrWhiteSpace(incoming.SourceInternalId)
                && current.SourceInternalId != incoming.SourceInternalId)
            {
                current.SourceInternalId = incoming.SourceInternalId;
            }
            if (!string.IsNullOrWhiteSpace(incoming.Stage) && current.IsTerminated != incoming.IsTerminated)
            {
                current.IsTerminated = incoming.IsTerminated;
                changed = true;
            }

            var savingsPercent = ComputeSavingsPercent(current.InitialPrice, current.FinalPrice);
            if (current.SavingsPercent != savingsPercent)
            {
                current.SavingsPercent = savingsPercent;
                changed = true;
            }

            if (changed)
                current.UpdatedAt = DateTime.UtcNow;
            return changed;
        }

        private static decimal? ComputeSavingsPercent(decimal? initial, decimal? final)
        {
            if (!initial.HasValue || !final.HasValue) return null;
            if (initial.Value <= 0) return null;
            var pct = (initial.Value - final.Value) / initial.Value * 100m;
            return Math.Round(pct, 2);
        }

        private void ReportTransport(int lawType, string url, Exception e)
        {
            var parserName = lawType == 44
                ? Contracts44ListParser.ParserName
                : Contracts223ListParser.ParserName;

            _parserHealth.Report(new ParseResult<List<Contract>>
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
        }

        // Финализирует один закон после прохода: статус ("ok"/"parse_error"),
        // SyncedAt = now (ставится В ОБОИХ случаях — см. комментарий в блоке ошибки),
        // и пересчёт общего ContractsSyncedAt = min(44, 223), когда оба закона
        // уже обработаны. Транспортные сбои сюда не доходят (там ранний return).
        private async Task FinalizeLawAsync(string customerInn, int lawType, string status)
        {
            var profile = await _profiles.GetByInnLightAsync(customerInn);
            if (profile == null) return;

            var syncedAt = DateTime.UtcNow;

            // Будущие значения обоих законов → общий ContractsSyncedAt = min(44, 223),
            // когда оба закона уже обработаны (иначе null). 44/223-проходы
            // сериализованы одним Hangfire-локом, поэтому чтение второго закона
            // консистентно.
            var s44 = lawType == 44 ? syncedAt : profile.Contracts44SyncedAt;
            var s223 = lawType == 223 ? syncedAt : profile.Contracts223SyncedAt;
            DateTime? combined = s44.HasValue && s223.HasValue
                ? (s44.Value < s223.Value ? s44.Value : s223.Value)
                : null;

            // Точечный апдейт: пишем только sync-колонки, не трогая identity-поля,
            // которые параллельно может обновлять UpsertCustomerJob.
            await _profiles.UpdateContractsSyncAsync(customerInn, lawType, syncedAt, status, combined);
        }

        private static string NormalizeInn(string inn)
        {
            return System.Text.RegularExpressions.Regex.Replace(inn ?? "", @"\D+", "");
        }
    }
}
