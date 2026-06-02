using System.Text.RegularExpressions;
using TenderAI.Core.Constants;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Services;

namespace TenderAI.Infrastructure.Services
{
    // Customer Analytics v2 calculator.
    // Pure function: no EF Core, no HTTP, no GPT. It turns already materialized
    // Contract/Tender data into a versioned snapshot that can be stored as JSON.
    public static class CustomerAdvancedStatsCalculator
    {
        public static CustomerAnalyticsSnapshot Calculate(
            IReadOnlyList<Contract> contracts,
            IReadOnlyList<Tender> tenders,
            DateTime nowUtc,
            DateTime? statsCompletedAt = null)
        {
            var totalContracts = contracts.Count;
            var totalValue = SumFinalPrice(contracts);

            return new CustomerAnalyticsSnapshot
            {
                Version = CustomerAnalyticsSnapshot.CurrentVersion,
                CalculatedAt = nowUtc,
                DataCompleteness = BuildCompleteness(contracts, statsCompletedAt),
                ContractDynamics = BuildContractDynamics(contracts),
                LawBreakdown = BuildLawBreakdown(contracts, totalContracts, totalValue),
                StageBreakdown = BuildStageBreakdown(contracts, totalContracts, totalValue),
                ProcurementMethodBreakdown = BuildProcurementMethodBreakdown(contracts, totalContracts, totalValue),
                ProcurementTypeBreakdown = BuildProcurementTypeBreakdown(contracts, totalContracts, totalValue),
                SavingsHistogram = BuildSavingsHistogram(contracts),
                Suppliers = BuildSuppliers(contracts, totalValue),
                OkpdGroups = BuildOkpdGroups(contracts, totalValue),
                SupplierRegions = BuildSupplierRegions(contracts, totalValue)
            };
        }

        private static CustomerAnalyticsDataCompleteness BuildCompleteness(
            IReadOnlyList<Contract> contracts,
            DateTime? statsCompletedAt)
        {
            var total = contracts.Count;
            var detailsParsed = contracts.Count(c => c.DetailsParsedAt.HasValue);
            var withSavings = contracts.Count(c => c.SavingsPercent.HasValue);
            var withSupplier = contracts.Count(c => !string.IsNullOrWhiteSpace(c.SupplierInn));

            return new CustomerAnalyticsDataCompleteness
            {
                TotalContracts = total,
                DetailsParsedContracts = detailsParsed,
                ContractsWithSavingsPercent = withSavings,
                ContractsWithSupplier = withSupplier,
                DetailsParsedPercent = Percent(detailsParsed, total),
                SavingsCoveragePercent = Percent(withSavings, total),
                SupplierCoveragePercent = Percent(withSupplier, total),
                IsComplete = statsCompletedAt.HasValue && detailsParsed == total,
                StatsCompletedAt = statsCompletedAt
            };
        }

        private static List<CustomerMonthlyPoint> BuildContractDynamics(IReadOnlyList<Contract> contracts)
        {
            return contracts
                .Where(c => c.ConcludedAt.HasValue)
                .GroupBy(c => new
                {
                    c.ConcludedAt!.Value.Year,
                    c.ConcludedAt!.Value.Month
                })
                .Select(g => new CustomerMonthlyPoint
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Count = g.Count(),
                    TotalValue = Math.Round(g.Sum(c => c.FinalPrice ?? 0m), 2)
                })
                .OrderBy(p => p.Year)
                .ThenBy(p => p.Month)
                .ToList();
        }

        private static List<CustomerBreakdownItem> BuildLawBreakdown(
            IReadOnlyList<Contract> contracts,
            int totalContracts,
            decimal totalValue)
        {
            return contracts
                .GroupBy(c => c.LawType)
                .Select(g => BuildBreakdownItem(
                    key: g.Key.ToString(),
                    label: LawLabel(g.Key),
                    contracts: g,
                    totalContracts,
                    totalValue))
                .OrderByDescending(i => i.TotalValue)
                .ThenByDescending(i => i.Count)
                .ToList();
        }

        private static List<CustomerBreakdownItem> BuildStageBreakdown(
            IReadOnlyList<Contract> contracts,
            int totalContracts,
            decimal totalValue)
        {
            return contracts
                .GroupBy(c => string.IsNullOrWhiteSpace(c.Stage) ? "Не указан" : c.Stage.Trim())
                .Select(g => BuildBreakdownItem(
                    key: g.Key,
                    label: g.Key,
                    contracts: g,
                    totalContracts,
                    totalValue))
                .OrderByDescending(i => i.Count)
                .ThenByDescending(i => i.TotalValue)
                .ToList();
        }

        private static List<CustomerBreakdownItem> BuildProcurementMethodBreakdown(
            IReadOnlyList<Contract> contracts,
            int totalContracts,
            decimal totalValue)
        {
            return contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.ProcurementMethod))
                .GroupBy(c => NormalizeProcurementMethod(c.ProcurementMethod!))
                .Select(g => BuildBreakdownItem(
                    key: g.Key,
                    label: g.Key,
                    contracts: g,
                    totalContracts,
                    totalValue))
                .OrderByDescending(i => i.Count)
                .ThenByDescending(i => i.TotalValue)
                .ToList();
        }

        private static List<CustomerBreakdownItem> BuildProcurementTypeBreakdown(
            IReadOnlyList<Contract> contracts,
            int totalContracts,
            decimal totalValue)
        {
            return contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.ProcurementMethod))
                .GroupBy(c => ProcurementMethodClassifier.Classify(c.ProcurementMethod))
                .Select(g => BuildBreakdownItem(
                    key: ProcurementMethodClassifier.Key(g.Key),
                    label: ProcurementMethodClassifier.Label(g.Key),
                    contracts: g,
                    totalContracts,
                    totalValue))
                .OrderBy(i => i.Key == "unknown" ? 1 : 0)
                .ThenByDescending(i => i.Count)
                .ThenByDescending(i => i.TotalValue)
                .ToList();
        }

        private static CustomerBreakdownItem BuildBreakdownItem(
            string key,
            string label,
            IEnumerable<Contract> contracts,
            int totalContracts,
            decimal totalValue)
        {
            var list = contracts.ToList();
            var value = SumFinalPrice(list);
            return new CustomerBreakdownItem
            {
                Key = key,
                Label = label,
                Count = list.Count,
                TotalValue = value,
                CountPercent = Percent(list.Count, totalContracts),
                ValuePercent = Percent(value, totalValue)
            };
        }

        private static List<CustomerSavingsBucket> BuildSavingsHistogram(IReadOnlyList<Contract> contracts)
        {
            var known = contracts
                .Where(c => c.SavingsPercent.HasValue)
                .ToList();
            if (known.Count == 0) return [];

            var buckets = new[]
            {
                new SavingsBucketDefinition("negative", "Рост цены", null, 0m, static v => v < 0m),
                new SavingsBucketDefinition("zero", "Без снижения", 0m, 0m, static v => v == 0m),
                new SavingsBucketDefinition("0-5", "0-5%", 0m, 5m, static v => v > 0m && v <= 5m),
                new SavingsBucketDefinition("5-15", "5-15%", 5m, 15m, static v => v > 5m && v <= 15m),
                new SavingsBucketDefinition("15-30", "15-30%", 15m, 30m, static v => v > 15m && v <= 30m),
                new SavingsBucketDefinition("30-plus", "30%+", 30m, null, static v => v > 30m)
            };

            return buckets
                .Select(b =>
                {
                    var items = known.Where(c => b.Contains(c.SavingsPercent!.Value)).ToList();
                    return new CustomerSavingsBucket
                    {
                        Key = b.Key,
                        Label = b.Label,
                        FromPercent = b.FromPercent,
                        ToPercent = b.ToPercent,
                        Count = items.Count,
                        Percent = Percent(items.Count, known.Count),
                        TotalValue = SumFinalPrice(items)
                    };
                })
                .Where(b => b.Count > 0)
                .ToList();
        }

        private static List<CustomerSupplierAnalyticsItem> BuildSuppliers(
            IReadOnlyList<Contract> contracts,
            decimal totalValue)
        {
            return contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.SupplierInn))
                .GroupBy(c => c.SupplierInn!, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    var value = SumFinalPrice(g);
                    return new CustomerSupplierAnalyticsItem
                    {
                        Inn = g.Key,
                        Name = g.Select(c => c.SupplierName)
                            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                        Count = g.Count(),
                        TotalValue = value,
                        ValueSharePercent = Percent(value, totalValue)
                    };
                })
                .OrderByDescending(s => s.TotalValue)
                .ThenByDescending(s => s.Count)
                .ToList();
        }

        private static List<CustomerOkpdAnalyticsItem> BuildOkpdGroups(
            IReadOnlyList<Contract> contracts,
            decimal totalValue)
        {
            return contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.OkpdCode))
                .GroupBy(c => NormalizeOkpdGroupCode(c.OkpdCode!))
                .Select(g =>
                {
                    var value = SumFinalPrice(g);
                    return new CustomerOkpdAnalyticsItem
                    {
                        Code = g.Key,
                        Name = g.Select(c => c.OkpdName)
                            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                        Count = g.Count(),
                        TotalValue = value,
                        ValueSharePercent = Percent(value, totalValue)
                    };
                })
                .OrderByDescending(o => o.TotalValue)
                .ThenByDescending(o => o.Count)
                .ToList();
        }

        private static List<CustomerRegionItem> BuildSupplierRegions(
            IReadOnlyList<Contract> contracts,
            decimal totalValue)
        {
            var withSupplier = contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.SupplierInn))
                .ToList();
            if (withSupplier.Count == 0) return [];

            var totalSuppliers = withSupplier
                .Select(c => c.SupplierInn!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            return withSupplier
                .GroupBy(c => RegionCodeFromInn(c.SupplierInn!))
                .Select(g =>
                {
                    var value = SumFinalPrice(g);
                    var suppliers = g
                        .Select(c => c.SupplierInn!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count();
                    return new CustomerRegionItem
                    {
                        Code = g.Key,
                        Name = RegionMap.GetName(g.Key) ?? $"Регион {g.Key}",
                        SupplierCount = suppliers,
                        ContractCount = g.Count(),
                        TotalValue = value,
                        SupplierSharePercent = Percent(suppliers, totalSuppliers),
                        ValueSharePercent = Percent(value, totalValue)
                    };
                })
                .OrderByDescending(r => r.SupplierCount)
                .ThenByDescending(r => r.TotalValue)
                .ToList();
        }

        // Регион поставщика = первые 2 цифры ИНН (код субъекта РФ).
        private static string RegionCodeFromInn(string inn)
        {
            var digits = new string(inn.Where(char.IsDigit).ToArray());
            return digits.Length >= 2 ? digits[..2] : "00";
        }

        private static string NormalizeOkpdGroupCode(string code)
        {
            var match = Regex.Match(code, @"^\s*(\d{2}\.\d{2})");
            return match.Success ? match.Groups[1].Value : code.Trim();
        }

        private static string LawLabel(int lawType)
        {
            return lawType switch
            {
                44 => "44-ФЗ",
                223 => "223-ФЗ",
                _ => lawType.ToString()
            };
        }

        private static string NormalizeProcurementMethod(string value)
        {
            return Regex.Replace(value.Trim(), @"\s+", " ");
        }

        private static decimal SumFinalPrice(IEnumerable<Contract> contracts)
        {
            return Math.Round(contracts.Sum(c => c.FinalPrice ?? 0m), 2);
        }

        private static decimal Percent(int part, int total)
        {
            return total <= 0 ? 0m : Math.Round((decimal)part / total * 100m, 2);
        }

        private static decimal Percent(decimal part, decimal total)
        {
            return total <= 0 ? 0m : Math.Round(part / total * 100m, 2);
        }

        private sealed record SavingsBucketDefinition(
            string Key,
            string Label,
            decimal? FromPercent,
            decimal? ToPercent,
            Func<decimal, bool> Contains);
    }
}
