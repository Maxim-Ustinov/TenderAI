using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.Services;

namespace TenderAI.Infrastructure.Jobs
{
    public class CustomerAiSummaryJob
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly AppDbContext _db;
        private readonly CustomerAiSummaryService _summaryService;
        private readonly ICustomerProfileStatsRepository _statsRepository;
        private readonly ITokenUsageTracker _usageTracker;
        private readonly IConfiguration _config;
        private readonly ILogger<CustomerAiSummaryJob> _logger;
        private readonly CustomerAnalysisRequeueService _requeue;

        public CustomerAiSummaryJob(
            AppDbContext db,
            CustomerAiSummaryService summaryService,
            ICustomerProfileStatsRepository statsRepository,
            ITokenUsageTracker usageTracker,
            IConfiguration config,
            ILogger<CustomerAiSummaryJob> logger,
            CustomerAnalysisRequeueService requeue)
        {
            _db = db;
            _summaryService = summaryService;
            _statsRepository = statsRepository;
            _usageTracker = usageTracker;
            _config = config;
            _logger = logger;
            _requeue = requeue;
        }

        // Ретраим до 3 раз: пустой/битый ответ GPT часто разовый (контент-фильтр,
        // кривой JSON). При исчерпании попыток оставляем job в Failed (виден в
        // дашборде), а НЕ удаляем молча — иначе заказчик навсегда остаётся без
        // портрета и это нечем заметить (был баг с ИНН 0203002170).
        [DisableConcurrentExecution(timeoutInSeconds: 300)]
        [AutomaticRetry(Attempts = 3, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
        public async Task Run(Guid customerProfileId)
        {
            var minContracts = Math.Max(1, _config.GetValue<int?>("Customer:AiSummaryMinContracts") ?? 5);
            var recentSampleSize = Math.Clamp(
                _config.GetValue<int?>("Customer:AiSummaryRecentSampleSize") ?? 10,
                0,
                30);
            var budgetGuardPct = Math.Clamp(
                _config.GetValue<int?>("Customer:AiSummaryBudgetGuardPct") ?? 80,
                1,
                100);

            var profile = await _db.CustomerProfiles
                .AsNoTracking()
                .Include(p => p.Stats)
                .FirstOrDefaultAsync(p => p.Id == customerProfileId);
            if (profile?.Stats == null)
            {
                _logger.LogDebug(
                    "CustomerAiSummaryJob: profile or stats not found ({CustomerProfileId})",
                    customerProfileId);
                return;
            }

            var stats = profile.Stats;
            if (!stats.StatsCompletedAt.HasValue)
            {
                _logger.LogDebug(
                    "CustomerAiSummaryJob: skip {Inn}, stats collection is not complete",
                    profile.Inn);
                return;
            }

            if (stats.TotalContracts < minContracts)
            {
                _logger.LogDebug(
                    "CustomerAiSummaryJob: skip {Inn}, not enough contracts ({Total} < {Min})",
                    profile.Inn,
                    stats.TotalContracts,
                    minContracts);
                return;
            }

            var budget = await _usageTracker.CheckBudgetAsync();
            var guardRub = budget.BudgetRub * budgetGuardPct / 100m;
            if (budget.CurrentCostRub >= guardRub)
            {
                _logger.LogWarning(
                    "CustomerAiSummaryJob: deferred {Inn}, budget guard {Current:F2}/{Guard:F2} ₽ ({Pct}%)",
                    profile.Inn,
                    budget.CurrentCostRub,
                    guardRub,
                    budgetGuardPct);
                return;
            }

            List<Contract> recentContracts = recentSampleSize == 0
                ? []
                : await _db.Contracts
                    .AsNoTracking()
                    .Where(c => c.CustomerInn == profile.Inn)
                    .OrderByDescending(c => c.ConcludedAt ?? DateTime.MinValue)
                    .Take(recentSampleSize)
                    .ToListAsync();

            var result = await _summaryService.Generate(profile, stats, recentContracts);
            if (result == null || string.IsNullOrWhiteSpace(result.Summary))
            {
                _logger.LogWarning(
                    "CustomerAiSummaryJob: empty summary for {Inn} (contracts={Total}) — will retry",
                    profile.Inn,
                    stats.TotalContracts);
                throw new InvalidOperationException(
                    $"CustomerAiSummaryJob: GPT returned empty summary for {profile.Inn}");
            }

            // Учёт токенов только когда OpenAI реально вернул usage. Угадывать
            // split input/output без него — попадание мимо счёта в рублях
            // (input/output тарифицируются по разной ставке у OpenAI).
            var tokensIn = result.TokensIn ?? 0;
            var tokensOut = result.TokensOut ?? 0;
            var total = result.TokensUsed ?? (tokensIn + tokensOut);
            if (result.TokensIn.HasValue || result.TokensOut.HasValue)
            {
                await _usageTracker.RecordUsageAsync(tokensIn, tokensOut);
            }
            else
            {
                _logger.LogWarning(
                    "CustomerAiSummaryJob: OpenAI usage missing for {Inn} — not recording tokens",
                    profile.Inn);
            }

            await _statsRepository.UpdateAiSummaryAsync(
                profile.Id,
                result.Summary.Trim(),
                result.ReliabilityScore,
                result.RedFlags.Count == 0 ? null : JsonSerializer.Serialize(result.RedFlags, JsonOptions),
                DateTime.UtcNow,
                stats.TotalContracts,
                total);

            _logger.LogInformation(
                "CustomerAiSummaryJob: generated for {Inn}, reliability={Reliability}, flags={Flags}, tokens={Tokens}",
                profile.Inn,
                result.ReliabilityScore,
                result.RedFlags.Count,
                total);

            // Портрет готов → переанализируем тендеры этого заказчика с учётом него
            // (preliminary → done и протухшие done с новым customer-контекстом).
            await _requeue.EnqueueForCustomerAsync(profile.Inn, DateTime.UtcNow);
        }
    }
}
