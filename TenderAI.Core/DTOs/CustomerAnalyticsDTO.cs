using System.Text.Json;
using TenderAI.Core.Entities;

namespace TenderAI.Core.DTOs
{
    public class CustomerAnalyticsDTO
    {
        public CustomerProfileDTO Profile { get; set; } = null!;
        public CustomerProfileStatsDTO? Stats { get; set; }
        public bool StatsLocked { get; set; }

        public static CustomerAnalyticsDTO FromEntity(CustomerProfile profile, bool includeStats)
        {
            return new CustomerAnalyticsDTO
            {
                Profile = CustomerProfileDTO.FromEntity(profile),
                Stats = includeStats && profile.Stats != null
                    ? CustomerProfileStatsDTO.FromEntity(profile.Stats)
                    : null,
                StatsLocked = !includeStats
            };
        }
    }

    public class CustomerProfileDTO
    {
        public string Inn { get; set; } = null!;
        public string? Kpp { get; set; }
        public string? Ogrn { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public string? Address { get; set; }
        public DateTime? RegisteredAt { get; set; }
        public List<string> Okveds { get; set; } = [];
        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }
        public DateTime ProfileSyncedAt { get; set; }
        public DateTime? ContractsSyncedAt { get; set; }
        public string? SyncStatus { get; set; }

        public static CustomerProfileDTO FromEntity(CustomerProfile profile)
        {
            return new CustomerProfileDTO
            {
                Inn = profile.Inn,
                Kpp = profile.Kpp,
                Ogrn = profile.Ogrn,
                Name = profile.Name,
                ShortName = profile.ShortName,
                Address = profile.Address,
                RegisteredAt = profile.RegisteredAt,
                Okveds = ParseStringList(profile.OkvedsJson),
                ContactEmail = profile.ContactEmail,
                ContactPhone = profile.ContactPhone,
                ProfileSyncedAt = profile.ProfileSyncedAt,
                ContractsSyncedAt = profile.ContractsSyncedAt,
                SyncStatus = profile.SyncStatus
            };
        }

        private static List<string> ParseStringList(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return [];
            try
            {
                return JsonSerializer.Deserialize<List<string>>(json) ?? [];
            }
            catch
            {
                return [];
            }
        }
    }

    public class CustomerProfileStatsDTO
    {
        public int TotalContracts { get; set; }
        public decimal TotalContractsValue { get; set; }
        public int ContractsLast12Months { get; set; }
        public decimal? AvgSavingsPercent { get; set; }
        public decimal? AvgParticipantsPerContract { get; set; }
        public int UniqueSuppliersCount { get; set; }
        public decimal ContractsWithoutSavingsPercent { get; set; }
        public int SmpContractsCount { get; set; }
        public decimal SmpContractsPercent { get; set; }
        public int TerminatedContractsCount { get; set; }
        public decimal TerminatedContractsPercent { get; set; }
        public decimal? AvgContractValue { get; set; }
        public List<CustomerTopSupplierDTO> TopSuppliers { get; set; } = [];
        public List<CustomerTopOkpdDTO> TopOkpd { get; set; } = [];
        public CustomerAnalyticsSnapshot? AdvancedStats { get; set; }
        public string? AiSummary { get; set; }
        public int? ReliabilityScore { get; set; }
        public List<string> RedFlags { get; set; } = [];
        public DateTime? AiSummaryGeneratedAt { get; set; }
        public int AiSummaryBasedOnContractCount { get; set; }
        public DateTime CalculatedAt { get; set; }
        public DateTime? StatsCompletedAt { get; set; }

        public static CustomerProfileStatsDTO FromEntity(CustomerProfileStats stats)
        {
            return new CustomerProfileStatsDTO
            {
                TotalContracts = stats.TotalContracts,
                TotalContractsValue = stats.TotalContractsValue,
                ContractsLast12Months = stats.ContractsLast12Months,
                AvgSavingsPercent = stats.AvgSavingsPercent,
                AvgParticipantsPerContract = stats.AvgParticipantsPerContract,
                UniqueSuppliersCount = stats.UniqueSuppliersCount,
                ContractsWithoutSavingsPercent = stats.ContractsWithoutSavingsPercent,
                SmpContractsCount = stats.SmpContractsCount,
                SmpContractsPercent = stats.SmpContractsPercent,
                TerminatedContractsCount = stats.TerminatedContractsCount,
                TerminatedContractsPercent = stats.TerminatedContractsPercent,
                AvgContractValue = stats.AvgContractValue,
                TopSuppliers = ParseList<CustomerTopSupplierDTO>(stats.TopSuppliersJson),
                TopOkpd = ParseList<CustomerTopOkpdDTO>(stats.TopOkpdJson),
                AdvancedStats = ParseObject<CustomerAnalyticsSnapshot>(stats.AdvancedAnalyticsJson),
                AiSummary = stats.AiSummary,
                ReliabilityScore = stats.ReliabilityScore,
                RedFlags = ParseList<string>(stats.RedFlagsJson),
                AiSummaryGeneratedAt = stats.AiSummaryGeneratedAt,
                AiSummaryBasedOnContractCount = stats.AiSummaryBasedOnContractCount,
                CalculatedAt = stats.CalculatedAt,
                StatsCompletedAt = stats.StatsCompletedAt
            };
        }

        private static List<T> ParseList<T>(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return [];
            try
            {
                return JsonSerializer.Deserialize<List<T>>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
            }
            catch
            {
                return [];
            }
        }

        private static T? ParseObject<T>(string? json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<T>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return null;
            }
        }
    }

    public class CustomerTopSupplierDTO
    {
        public string Inn { get; set; } = null!;
        public string? Name { get; set; }
        public int Count { get; set; }
        public decimal TotalValue { get; set; }
    }

    public class CustomerTopOkpdDTO
    {
        public string Code { get; set; } = null!;
        public string? Name { get; set; }
        public int Count { get; set; }
        public decimal TotalValue { get; set; }
    }
}
