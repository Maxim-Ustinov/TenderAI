using Hangfire;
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
    // Recurring job (Tier 2, ветка B): собирает число участников из протокола
    // подведения итогов для контрактов 44-ФЗ → Contract.ParticipantsCount/
    // AdmittedCount. Дорого (3 HTTP-хопа на закупку), поэтому консервативно:
    // малый батч, кэп ≤N свежих договоров на заказчика, delay между запросами.
    // Маркер ParticipantsParsedAt ставится всегда (даже при пустом результате) —
    // без бесконечного перепарсинга.
    //
    // Цепочка на закупку (через Contract.TenderRegNumber):
    //   common-info (generic) → код процедуры из HTML (редирект-таб ea20/…)
    //   → {proc}/view/supplier-results.html → protocolId подведения итогов
    //   → {proc}/view/protocol/protocol-bid-list.html → ProtocolParticipantsParser
    //
    // 223-ФЗ не берём (часто не раскрывает участников; spike не подтверждён).
    // После батча — enqueue CustomerStatsRecalcJob по каждому затронутому ИНН
    // (там пересчитается AvgParticipantsPerContract и снимется GPT-гейт).
    public class ProtocolParticipantsJob
    {
        private readonly HttpClient _httpClient;
        private readonly AppDbContext _db;
        private readonly ProtocolParticipantsParser _parser;
        private readonly IParserHealthMonitor _parserHealth;
        private readonly IParserHtmlSnapshotStore _snapshots;
        private readonly IConfiguration _config;
        private readonly ILogger<ProtocolParticipantsJob> _logger;

        public ProtocolParticipantsJob(
            HttpClient httpClient,
            AppDbContext db,
            ProtocolParticipantsParser parser,
            IParserHealthMonitor parserHealth,
            IParserHtmlSnapshotStore snapshots,
            IConfiguration config,
            ILogger<ProtocolParticipantsJob> logger)
        {
            _httpClient = httpClient;
            _db = db;
            _parser = parser;
            _parserHealth = parserHealth;
            _snapshots = snapshots;
            _config = config;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1800)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run()
        {
            var cap = Math.Clamp(_config.GetValue<int?>("Participants:PerCustomerCap") ?? 30, 1, 200);
            var batchSize = Math.Clamp(_config.GetValue<int?>("Participants:BatchSize") ?? 5, 1, 50);
            var delayMs = Math.Max(0, _config.GetValue<int?>("Participants:DelayBetweenRequestsMs") ?? 2000);

            // 44-ФЗ, есть номер закупки, ещё не пробовали, и у заказчика < cap уже
            // распарсенных (мягкий кэп — в пределах одного батча возможен небольшой
            // перебор). Свежие договоры — первыми.
            var contracts = await _db.Contracts
                .Where(c => c.LawType == 44
                         && c.TenderRegNumber != null && c.TenderRegNumber != ""
                         && c.ParticipantsParsedAt == null
                         && _db.Contracts.Count(c2 => c2.CustomerInn == c.CustomerInn
                                                   && c2.LawType == 44
                                                   && c2.ParticipantsParsedAt != null) < cap)
                .OrderByDescending(c => c.ConcludedAt)
                .Take(batchSize)
                .ToListAsync();
            if (contracts.Count == 0) return;

            var processed = new List<Contract>();
            var filled = 0;
            foreach (var contract in contracts)
            {
                bool reached;
                try
                {
                    reached = await TryFillParticipants(contract, delayMs);
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e,
                        "ProtocolParticipantsJob: failed for {RegNumber} (tender={Tender})",
                        contract.RegistryNumber, contract.TenderRegNumber);
                    reached = false;
                }

                if (!reached)
                    continue; // транспорт-сбой → не маркируем, повторим позже

                contract.ParticipantsParsedAt = DateTime.UtcNow;
                contract.UpdatedAt = DateTime.UtcNow;
                processed.Add(contract);
                if (contract.ParticipantsCount.HasValue) filled++;

                if (delayMs > 0) await Task.Delay(delayMs);
            }

            await _db.SaveChangesAsync();
            _logger.LogInformation(
                "ProtocolParticipantsJob: marked={Marked}/{Total}, withParticipants={Filled}",
                processed.Count, contracts.Count, filled);

            foreach (var inn in processed
                         .Select(c => c.CustomerInn)
                         .Where(i => !string.IsNullOrWhiteSpace(i))
                         .Distinct())
            {
                BackgroundJob.Enqueue<CustomerStatsRecalcJob>(j => j.Run(inn));
            }
        }

        // true  — дошли до bid-list (распарсили или нет) либо страница недоступна
        //         навсегда (4xx): маркер ставить можно.
        // false — транспорт-сбой / 5xx: повторить позже, маркер не ставим.
        private async Task<bool> TryFillParticipants(Contract contract, int delayMs)
        {
            var regNumber = contract.TenderRegNumber!;

            var commonUrl = ProtocolParticipantsParser.BuildNoticeCommonInfoUrl(regNumber);
            var f1 = await Fetch(commonUrl, contract);
            if (f1.TransportFailed) return false;
            var procedure = f1.Html == null ? null : ProtocolParticipantsParser.ExtractProcedureCode(f1.Html);
            if (string.IsNullOrEmpty(procedure)) return true; // не определили процедуру → оседаем без данных

            if (delayMs > 0) await Task.Delay(delayMs);

            var srUrl = ProtocolParticipantsParser.BuildSupplierResultsUrl(procedure, regNumber);
            var f2 = await Fetch(srUrl, contract);
            if (f2.TransportFailed) return false;
            var protocolId = f2.Html == null ? null : ProtocolParticipantsParser.ExtractFinalProtocolId(f2.Html);
            if (string.IsNullOrEmpty(protocolId)) return true; // нет итогового протокола (напр. несостоявшаяся)

            if (delayMs > 0) await Task.Delay(delayMs);

            var blUrl = ProtocolParticipantsParser.BuildBidListUrl(procedure, regNumber, protocolId);
            var f3 = await Fetch(blUrl, contract);
            if (f3.TransportFailed) return false;
            if (f3.Html != null)
            {
                var result = _parser.ParseBidList(f3.Html, blUrl);
                await ReportAndSnapshot(result, f3.Html);
                if (result.Success && result.Item != null)
                {
                    contract.ParticipantsCount = result.Item.SubmittedCount;
                    contract.AdmittedCount = result.Item.AdmittedCount;
                }
            }
            return true;
        }

        // 4xx (в т.ч. 404 — закупки/протокола нет) → (null, false): постоянная
        // ситуация, оседаем без ретраев. 5xx/сетевой сбой → (null, true): повтор.
        private async Task<(string? Html, bool TransportFailed)> Fetch(string url, Contract contract)
        {
            try
            {
                using var resp = await _httpClient.GetAsync(url);
                if ((int)resp.StatusCode is >= 400 and < 500)
                    return (null, false);
                resp.EnsureSuccessStatusCode();
                return (await resp.Content.ReadAsStringAsync(), false);
            }
            catch (Exception e)
            {
                _parserHealth.Report(new ParseResult<object>
                {
                    Success = false,
                    ParserName = ProtocolParticipantsParser.ParserName,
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
                    "ProtocolParticipantsJob fetch failed for {RegNumber} ({Url})",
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
