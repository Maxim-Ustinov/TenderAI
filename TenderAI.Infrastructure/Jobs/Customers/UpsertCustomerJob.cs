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
    public class UpsertCustomerJob
    {
        private readonly HttpClient _httpClient;
        private readonly ICustomerProfileRepository _profiles;
        private readonly CustomerOrganizationParser _parser;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _snapshots;
        private readonly IConfiguration _config;
        private readonly ILogger<UpsertCustomerJob> _logger;

        public UpsertCustomerJob(
            HttpClient httpClient,
            ICustomerProfileRepository profiles,
            CustomerOrganizationParser parser,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore snapshots,
            IConfiguration config,
            ILogger<UpsertCustomerJob> logger)
        {
            _httpClient = httpClient;
            _profiles = profiles;
            _parser = parser;
            _parserHealth = parserHealth;
            _snapshots = snapshots;
            _config = config;
            _logger = logger;
        }

        // Соглашение для parser-jobs: не ретраим больше 1 раза. Каждый запрос к
        // zakupki.gov.ru — это шанс схватить капчу/бан. Транспортные сбои уже
        // отрапортованы в parser-health, повторный авторетрай только усугубит.
        [DisableConcurrentExecution(timeoutInSeconds: 600)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run(string inn)
        {
            inn = NormalizeInn(inn);
            if (!InnUtil.IsValid(inn))
            {
                _logger.LogWarning("UpsertCustomerJob: invalid INN '{Inn}', skip", inn);
                return;
            }

            var existing = await _profiles.GetByInnLightAsync(inn);
            // refreshDays синхронизирован с CustomerProfileRefreshJob (тот же конфиг) —
            // иначе координатор слал бы профили, которые этот гейт тут же скипает.
            var refreshDays = Math.Max(1, _config.GetValue<int?>("Customer:OrganizationRefreshDays") ?? 7);
            if (existing != null && existing.ProfileSyncedAt > DateTime.UtcNow.AddDays(-refreshDays))
            {
                _logger.LogInformation(
                    "Customer profile {Inn} was synced recently ({Status}), skip",
                    inn,
                    existing.SyncStatus);
                if (existing.ContractsSyncedAt == null)
                    EnqueueContractsParse(inn);
                return;
            }

            var searchUrl = CustomerOrganizationParser.BuildSearchUrl(inn);
            string searchHtml;
            try
            {
                searchHtml = await _httpClient.GetStringAsync(searchUrl);
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, "Failed to fetch organization search page for INN {Inn}", inn);
                ReportTransport(searchUrl, e);
                return;
            }

            var infoUrls = _parser.ExtractOrganizationInfoUrls(searchHtml);
            if (infoUrls.Count == 0)
            {
                // Легитимный «0 организаций» (search-results__total = 0) → not_found.
                // Это не сбой парсера — в health не шумим.
                if (_parser.IsEmptyResults(searchHtml))
                {
                    await UpsertNotFound(existing, inn);
                    EnqueueContractsParse(inn);
                    return;
                }

                // Ссылок нет И маркера пустоты нет → страница аномальная (сайт мог
                // деградировать под 200). Трактуем как transient: фиксируем структурный
                // сбой + снапшот для мониторинга, но НЕ клеим not_found — профиль
                // остаётся на повтор (координатор/триггер подхватят), как при
                // транспортном сбое. Иначе временный сбой ЕИС отравлял сотни профилей.
                var issue = new ParseIssue
                {
                    Field = "OrganizationInfoUrl",
                    Severity = ParseIssueSeverity.Warning,
                    Message = "No org info links and no empty-results marker — page possibly degraded",
                    SelectorXPath = "//*[@href or @onclick] → /epz/organization/viewNNN/info.html"
                };
                var snapshot = await _snapshots.SaveAsync(
                    CustomerOrganizationParser.ParserName,
                    searchUrl,
                    searchHtml,
                    "organization-search-unexpected",
                    [issue]);

                _parserHealth.Report(new ParseResult<CustomerProfile>
                {
                    Success = false,
                    ParserName = CustomerOrganizationParser.ParserName,
                    SourceUrl = searchUrl,
                    FailureCategory = ParseFailureCategory.Structural,
                    FieldsMissing = ["OrganizationInfoUrl"],
                    Issues = [issue],
                    RawHtmlSnapshotPath = snapshot
                });

                // Новый ИНН + аномальная страница: создаём stub с древним ProfileSyncedAt,
                // чтобы CustomerProfileRefreshJob (он сканирует только существующие профили)
                // повторил sync. Иначе transient-сбой на ПЕРВОМ sync потерял бы заказчика
                // до следующего случайного триггера по тендеру.
                if (existing == null)
                    await _profiles.AddAsync(new CustomerProfile
                    {
                        Id = Guid.NewGuid(),
                        Inn = inn,
                        CreatedAt = DateTime.UtcNow,
                        ProfileSyncedAt = DateTime.UnixEpoch,
                        SyncStatus = null
                    });
                return;
            }

            CustomerProfile? merged = existing;
            var parsedAny = false;
            foreach (var infoUrl in infoUrls.Take(4))
            {
                string html;
                try
                {
                    html = await _httpClient.GetStringAsync(infoUrl);
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e, "Failed to fetch organization info {Url}", infoUrl);
                    ReportTransport(infoUrl, e);
                    continue;
                }

                var result = _parser.ParseInfoPage(html, infoUrl, inn);
                if (!result.Success)
                {
                    result.RawHtmlSnapshotPath = await _snapshots.SaveAsync(
                        CustomerOrganizationParser.ParserName,
                        infoUrl,
                        html,
                        result.FailureCategory.ToString().ToLowerInvariant(),
                        result.Issues);
                }
                _parserHealth.Report(result);

                if (result.Item == null || !result.Success)
                    continue;

                merged = Merge(merged, result.Item);
                parsedAny = true;
                await Task.Delay(500);
            }

            if (!parsedAny || merged == null)
            {
                await UpsertNotFound(existing, inn);
                return;
            }

            merged.SyncStatus = "ok";
            merged.ProfileSyncedAt = DateTime.UtcNow;
            if (existing == null)
                await _profiles.AddAsync(merged);
            else
                await _profiles.UpdateProfileFieldsAsync(merged);

            _logger.LogInformation("Customer profile {Inn} synced ({Name})", inn, merged.Name);

            // Запускаем парсинг истории контрактов/договоров — отдельный job
            // на каждый закон, чтобы транспортный сбой по 44 не блокировал 223.
            // CustomerContractsParseJob сам решит делать инкрементальный sync
            // или полный по своему ContractsSyncedAt (в Блоке 5 будет gate).
            EnqueueContractsParse(inn);
        }

        private static void EnqueueContractsParse(string inn)
        {
            BackgroundJob.Enqueue<CustomerContractsParseJob>(j => j.Run(inn, 44));
            BackgroundJob.Enqueue<CustomerContractsParseJob>(j => j.Run(inn, 223));
        }

        private void ReportTransport(string url, Exception e)
        {
            _parserHealth.Report(new ParseResult<CustomerProfile>
            {
                Success = false,
                ParserName = CustomerOrganizationParser.ParserName,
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

        private async Task UpsertNotFound(CustomerProfile? existing, string inn)
        {
            var profile = existing ?? new CustomerProfile
            {
                Id = Guid.NewGuid(),
                Inn = inn,
                CreatedAt = DateTime.UtcNow
            };

            profile.ProfileSyncedAt = DateTime.UtcNow;
            profile.SyncStatus = "not_found";

            if (existing == null)
                await _profiles.AddAsync(profile);
            else
                await _profiles.UpdateProfileFieldsAsync(profile);
        }

        private static CustomerProfile Merge(CustomerProfile? existing, CustomerProfile parsed)
        {
            var target = existing ?? new CustomerProfile
            {
                Id = parsed.Id,
                Inn = parsed.Inn,
                CreatedAt = DateTime.UtcNow
            };

            target.Kpp ??= parsed.Kpp;
            target.Ogrn ??= parsed.Ogrn;
            target.Name ??= parsed.Name;
            target.ShortName ??= parsed.ShortName;
            target.Address ??= parsed.Address;
            target.RegisteredAt ??= parsed.RegisteredAt;
            target.OkvedsJson = MergeJsonArrays(target.OkvedsJson, parsed.OkvedsJson);
            target.OkpoCode ??= parsed.OkpoCode;
            target.OkatoCode ??= parsed.OkatoCode;
            target.OktmoCode ??= parsed.OktmoCode;
            target.ContactEmail ??= parsed.ContactEmail;
            target.ContactPhone ??= parsed.ContactPhone;
            target.IcoCodesJson = MergeJsonArrays(target.IcoCodesJson, parsed.IcoCodesJson);
            target.ProfileSyncedAt = DateTime.UtcNow;
            return target;
        }

        private static string? MergeJsonArrays(string? left, string? right)
        {
            var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Add(left);
            Add(right);
            return values.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(values.OrderBy(v => v));

            void Add(string? json)
            {
                if (string.IsNullOrWhiteSpace(json)) return;
                try
                {
                    var items = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? [];
                    foreach (var item in items.Where(i => !string.IsNullOrWhiteSpace(i)))
                        values.Add(item);
                }
                catch
                {
                    values.Add(json);
                }
            }
        }

        private static string NormalizeInn(string inn)
        {
            return System.Text.RegularExpressions.Regex.Replace(inn, @"\D+", "");
        }
    }
}
