using System.Text.Json;
using System.Text.Json.Serialization;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Services;

namespace TenderAI.Infrastructure.Jobs
{
    // On-demand job: пересчитывает числовые агрегаты CustomerProfileStats
    // для одного заказчика по ИНН. Триггерится из CustomerContractsParseJob
    // (после добавления контрактов) и из ContractDetailParseJob (после
    // обогащения деталями) — в обоих случаях контракты в БД изменились,
    // и старая статистика устарела.
    //
    // Чистая БД-job: НЕТ HTTP, НЕТ LLM. Стоимость — копеечная: ToListAsync
    // по индексу (CustomerInn, ConcludedAt) + проход по списку в памяти.
    //
    // AI-поля (AiSummary, ReliabilityScore, RedFlagsJson) не трогаются —
    // их обновляет CustomerAiSummaryJob (Блок 7) через UpdateAiSummaryAsync.
    public class CustomerStatsRecalcJob
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly ICustomerProfileRepository _profiles;
        private readonly IContractRepository _contracts;
        private readonly ICustomerProfileStatsRepository _stats;
        private readonly IConfiguration _config;
        private readonly ILogger<CustomerStatsRecalcJob> _logger;
        private readonly CustomerAnalysisRequeueService _requeue;

        public CustomerStatsRecalcJob(
            ICustomerProfileRepository profiles,
            IContractRepository contracts,
            ICustomerProfileStatsRepository stats,
            IConfiguration config,
            ILogger<CustomerStatsRecalcJob> logger,
            CustomerAnalysisRequeueService requeue)
        {
            _profiles = profiles;
            _contracts = contracts;
            _stats = stats;
            _config = config;
            _logger = logger;
            _requeue = requeue;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 60)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run(string customerInn)
        {
            if (string.IsNullOrWhiteSpace(customerInn)) return;

            var profile = await _profiles.GetByInnLightAsync(customerInn);
            if (profile == null)
            {
                _logger.LogDebug(
                    "CustomerStatsRecalcJob: profile not found for INN {Inn}, skip",
                    customerInn);
                return;
            }

            var previousStats = await _stats.GetAsync(profile.Id);
            var contractsList = await _contracts
                .QueryByCustomerInn(customerInn)
                .ToListAsync();

            var stats = CustomerStatsCalculator.Calculate(
                profile.Id,
                contractsList,
                DateTime.UtcNow);
            stats.StatsCompletedAt = IsStatsComplete(
                profile.Contracts44SyncedAt,
                profile.Contracts223SyncedAt,
                profile.Contracts44SyncStatus,
                profile.Contracts223SyncStatus,
                contractsList)
                ? stats.CalculatedAt
                : null;

            var advancedSnapshot = CustomerAdvancedStatsCalculator.Calculate(
                contractsList,
                [],
                stats.CalculatedAt,
                stats.StatsCompletedAt);
            stats.AdvancedAnalyticsJson = JsonSerializer.Serialize(advancedSnapshot, JsonOptions);
            stats.AdvancedAnalyticsVersion = CustomerAnalyticsSnapshot.CurrentVersion;
            stats.AdvancedAnalyticsCalculatedAt = stats.CalculatedAt;

            var shouldEnqueueAiSummary = CustomerAiSummaryService.ShouldRegenerate(
                stats,
                previousStats,
                Math.Max(1, _config.GetValue<int?>("Customer:AiSummaryMinContracts") ?? 5),
                Math.Max(1, _config.GetValue<int?>("Customer:AiSummaryDeltaMinAbsolute") ?? 20),
                Math.Max(1, _config.GetValue<int?>("Customer:AiSummaryDeltaPercentageInverse") ?? 20),
                Math.Max(0m, _config.GetValue<decimal?>("Customer:AiSummaryAnomalyThreshold") ?? 5m));

            // GPT-портрет ждёт, пока «осядут» участники заказчика (Tier 2, ветка B):
            // либо собраны ≤cap свежих 44-ФЗ, либо подходящих контрактов больше нет.
            // Маркер ParticipantsParsedAt ставится даже при неудаче парса → не виснет.
            var participantsCap = Math.Max(1, _config.GetValue<int?>("Participants:PerCustomerCap") ?? 30);
            var participantsParsed = contractsList.Count(c => c.LawType == 44 && c.ParticipantsParsedAt != null);
            var participantsPending = contractsList.Count(c =>
                c.LawType == 44 && !string.IsNullOrWhiteSpace(c.TenderRegNumber) && c.ParticipantsParsedAt == null);
            var participantsSettled = participantsPending == 0 || participantsParsed >= participantsCap;

            await _stats.UpsertAggregatesAsync(stats);
            if (!stats.StatsCompletedAt.HasValue)
                await _requeue.InvalidateForCustomerAsync(customerInn);

            var aiSummaryQueued = stats.StatsCompletedAt.HasValue && participantsSettled && shouldEnqueueAiSummary;
            if (aiSummaryQueued)
                BackgroundJob.Enqueue<CustomerAiSummaryJob>(j => j.Run(profile.Id));

            // Обратный триггер: числа заказчика ТОЛЬКО ЧТО собрались (переход
            // null→complete) → его preliminary-тендеры (и протухшие done) в
            // состояние-2. Только на переходе: StatsCompletedAt = CalculatedAt
            // бампается каждый пересчёт, иначе гоняли бы combine вхолостую.
            // Портрет, когда дозреет, дёрнет триггер ещё раз из CustomerAiSummaryJob.
            var justCompleted = previousStats?.StatsCompletedAt == null && stats.StatsCompletedAt.HasValue;
            if (justCompleted)
                await _requeue.EnqueueForCustomerAsync(customerInn, stats.StatsCompletedAt!.Value);

            _logger.LogInformation(
                "CustomerStatsRecalcJob: {Inn} → total={Total}, avgSavings={AvgSavings:0.##}%, uniqueSuppliers={UniqSup}, completed={Completed}, participantsSettled={Settled}, aiSummaryQueued={Queued}",
                customerInn,
                stats.TotalContracts,
                stats.AvgSavingsPercent ?? -1m,
                stats.UniqueSuppliersCount,
                stats.StatsCompletedAt.HasValue,
                participantsSettled,
                aiSummaryQueued);
        }

        private static bool IsStatsComplete(
            DateTime? contracts44SyncedAt,
            DateTime? contracts223SyncedAt,
            string? contracts44SyncStatus,
            string? contracts223SyncStatus,
            IReadOnlyList<Contract> contracts)
        {
            // Закон считается «известным» если либо был успешный проход (SyncedAt),
            // либо парсер прочно ломается на DOM (SyncStatus = "parse_error") —
            // тогда дальше ждать всё равно нечего и блокировать baseline нельзя.
            if (!IsLawKnown(contracts44SyncedAt, contracts44SyncStatus)) return false;
            if (!IsLawKnown(contracts223SyncedAt, contracts223SyncStatus)) return false;

            return contracts.All(c => c.DetailsParsedAt.HasValue);
        }

        private static bool IsLawKnown(DateTime? syncedAt, string? syncStatus)
        {
            return syncedAt.HasValue || string.Equals(syncStatus, "parse_error", StringComparison.Ordinal);
        }
    }
}
