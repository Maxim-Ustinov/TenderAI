using System.Text.Json;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    public static class CustomerAiSummaryPromptBuilder
    {
        public static string BuildPayload(
            CustomerProfile profile,
            CustomerProfileStats stats,
            IReadOnlyList<Contract> recentContracts)
        {
            var advancedSnapshot = GptJson.ParseObject<CustomerAnalyticsSnapshot>(
                stats.AdvancedAnalyticsJson);

            return JsonSerializer.Serialize(new
            {
                customer = new
                {
                    inn = profile.Inn,
                    name = profile.Name,
                    shortName = profile.ShortName,
                    regionOrAddress = profile.Address,
                    okveds = GptJson.ParseArray<string>(profile.OkvedsJson)
                },
                stats = new
                {
                    analyticsSummary = CustomerAnalyticsPromptBuilder.Build(advancedSnapshot),
                    previousSummary = stats.AiSummary,
                    previousReliabilityScore = stats.ReliabilityScore,
                    previousRedFlags = GptJson.ParseArray<string>(stats.RedFlagsJson),
                    stats.TotalContracts,
                    stats.TotalContractsValue,
                    stats.ContractsLast12Months,
                    stats.AvgSavingsPercent,
                    stats.UniqueSuppliersCount,
                    stats.ContractsWithoutSavingsPercent,
                    stats.SmpContractsCount,
                    stats.SmpContractsPercent,
                    stats.TerminatedContractsCount,
                    stats.TerminatedContractsPercent,
                    stats.AvgContractValue
                },
                recentContracts = recentContracts.Select(c => new
                {
                    c.RegistryNumber,
                    c.LawType,
                    c.SupplierName,
                    c.SupplierInn,
                    c.FinalPrice,
                    c.SavingsPercent,
                    c.OkpdCode,
                    c.OkpdName,
                    c.Stage,
                    c.ConcludedAt,
                    c.IsTerminated,
                    c.IsSmp
                })
            });
        }
    }
}
