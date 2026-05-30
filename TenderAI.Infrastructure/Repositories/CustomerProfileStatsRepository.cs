using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class CustomerProfileStatsRepository : ICustomerProfileStatsRepository
    {
        private readonly AppDbContext _db;

        public CustomerProfileStatsRepository(AppDbContext db)
        {
            _db = db;
        }

        public Task<CustomerProfileStats?> GetAsync(Guid customerProfileId)
        {
            return _db.CustomerProfileStats
                .FirstOrDefaultAsync(s => s.CustomerProfileId == customerProfileId);
        }

        public async Task UpsertAggregatesAsync(CustomerProfileStats stats)
        {
            var existing = await _db.CustomerProfileStats
                .FirstOrDefaultAsync(s => s.CustomerProfileId == stats.CustomerProfileId);

            if (existing == null)
            {
                _db.CustomerProfileStats.Add(stats);
            }
            else
            {
                existing.TotalContracts = stats.TotalContracts;
                existing.TotalContractsValue = stats.TotalContractsValue;
                existing.ContractsLast12Months = stats.ContractsLast12Months;
                existing.AvgSavingsPercent = stats.AvgSavingsPercent;
                existing.AvgParticipantsPerContract = stats.AvgParticipantsPerContract;
                existing.UniqueSuppliersCount = stats.UniqueSuppliersCount;
                existing.ContractsWithoutSavingsPercent = stats.ContractsWithoutSavingsPercent;
                existing.SmpContractsCount = stats.SmpContractsCount;
                existing.SmpContractsPercent = stats.SmpContractsPercent;
                existing.TerminatedContractsCount = stats.TerminatedContractsCount;
                existing.TerminatedContractsPercent = stats.TerminatedContractsPercent;
                existing.AvgContractValue = stats.AvgContractValue;
                existing.TopSuppliersJson = stats.TopSuppliersJson;
                existing.TopOkpdJson = stats.TopOkpdJson;
                existing.CalculatedAt = stats.CalculatedAt;
                existing.AdvancedAnalyticsJson = stats.AdvancedAnalyticsJson;
                existing.AdvancedAnalyticsVersion = stats.AdvancedAnalyticsVersion;
                existing.AdvancedAnalyticsCalculatedAt = stats.AdvancedAnalyticsCalculatedAt;
                existing.StatsCompletedAt = stats.StatsCompletedAt;
            }
            await _db.SaveChangesAsync();
        }

        public async Task UpdateAiSummaryAsync(
            Guid customerProfileId,
            string? aiSummary,
            int? reliabilityScore,
            string? redFlagsJson,
            DateTime generatedAt,
            int basedOnContractCount,
            int tokensUsed)
        {
            var existing = await _db.CustomerProfileStats
                .FirstOrDefaultAsync(s => s.CustomerProfileId == customerProfileId);

            if (existing == null)
            {
                existing = new CustomerProfileStats
                {
                    CustomerProfileId = customerProfileId,
                    CalculatedAt = generatedAt
                };
                _db.CustomerProfileStats.Add(existing);
            }

            existing.AiSummary = aiSummary;
            existing.ReliabilityScore = reliabilityScore;
            existing.RedFlagsJson = redFlagsJson;
            existing.AiSummaryGeneratedAt = generatedAt;
            existing.AiSummaryBasedOnContractCount = basedOnContractCount;
            existing.AiSummaryTokensUsed = tokensUsed;

            await _db.SaveChangesAsync();
        }
    }
}
