using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Services;

namespace TenderAI.Infrastructure.Services
{
    public class CustomerAiSummaryService
    {
        private readonly CustomerAiSummaryGptService _gpt;

        public CustomerAiSummaryService(CustomerAiSummaryGptService gpt)
        {
            _gpt = gpt;
        }

        public Task<CustomerAiSummaryResult?> Generate(
            CustomerProfile profile,
            CustomerProfileStats stats,
            IReadOnlyList<Contract> recentContracts)
        {
            return _gpt.GenerateCustomerAiSummary(profile, stats, recentContracts);
        }

        public static bool ShouldRegenerate(
            CustomerProfileStats currentStats,
            CustomerProfileStats? previousStats,
            int minContracts,
            int deltaMinAbsolute,
            int deltaPercentageInverse,
            decimal anomalyThreshold)
        {
            if (currentStats.TotalContracts < minContracts)
                return false;
            if (previousStats == null || string.IsNullOrWhiteSpace(previousStats.AiSummary))
                return true;
            if (currentStats.StatsCompletedAt.HasValue && !previousStats.StatsCompletedAt.HasValue)
                return true;

            var delta = currentStats.TotalContracts - previousStats.AiSummaryBasedOnContractCount;
            var relativeThreshold = deltaPercentageInverse <= 0
                ? currentStats.TotalContracts
                : currentStats.TotalContracts / deltaPercentageInverse;
            var threshold = Math.Max(deltaMinAbsolute, relativeThreshold);
            if (delta >= threshold)
                return true;

            if (currentStats.AvgSavingsPercent.HasValue && previousStats.AvgSavingsPercent.HasValue)
            {
                var diff = Math.Abs(currentStats.AvgSavingsPercent.Value - previousStats.AvgSavingsPercent.Value);
                if (diff >= anomalyThreshold)
                    return true;
            }
            else if (currentStats.AvgSavingsPercent.HasValue != previousStats.AvgSavingsPercent.HasValue)
            {
                return true;
            }

            return false;
        }
    }
}
