using System.Text.Json;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.Services
{
    // Чистая функция: на вход — материализованный список контрактов заказчика,
    // на выход — агрегаты для CustomerProfileStats. AI-поля (AiSummary,
    // ReliabilityScore, RedFlagsJson) не трогаются — их обновляет отдельный
    // путь через ICustomerProfileStatsRepository.UpdateAiSummaryAsync.
    //
    // Список передаётся уже из БД (Job делает ToListAsync), поэтому Calculator
    // не зависит от EF Core и тривиально юнит-тестируется: подал new List<Contract>
    // — получил CustomerProfileStats. При 100k+ контрактов на одного заказчика
    // материализация станет узким местом — тогда переедем на агрегацию в SQL.
    // Сейчас при сотнях контрактов на средного заказчика это решение проще
    // и быстрее (in-memory LINQ — миллисекунды).
    public static class CustomerStatsCalculator
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public static CustomerProfileStats Calculate(
            Guid customerProfileId,
            IReadOnlyList<Contract> contracts,
            DateTime nowUtc)
        {
            var total = contracts.Count;
            var twelveMonthsAgo = nowUtc.AddMonths(-12);

            var stats = new CustomerProfileStats
            {
                CustomerProfileId = customerProfileId,
                TotalContracts = total,
                CalculatedAt = nowUtc
            };
            if (total == 0)
                return stats;

            // Числовые агрегаты — единый проход по списку.
            decimal totalValue = 0m;
            int last12Months = 0;
            decimal savingsSum = 0m;
            int savingsCount = 0;
            int zeroSavings = 0;
            int smp = 0;
            int terminated = 0;
            decimal finalPriceSum = 0m;
            int finalPriceCount = 0;
            int participantsSum = 0;
            int participantsWithData = 0;
            var suppliers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var c in contracts)
            {
                if (c.FinalPrice.HasValue)
                {
                    totalValue += c.FinalPrice.Value;
                    finalPriceSum += c.FinalPrice.Value;
                    finalPriceCount++;
                }
                if (c.ConcludedAt.HasValue && c.ConcludedAt.Value > twelveMonthsAgo)
                    last12Months++;
                if (c.SavingsPercent.HasValue)
                {
                    savingsSum += c.SavingsPercent.Value;
                    savingsCount++;
                    if (c.SavingsPercent.Value == 0m) zeroSavings++;
                }
                if (c.IsSmp) smp++;
                if (c.IsTerminated) terminated++;
                if (!string.IsNullOrWhiteSpace(c.SupplierInn))
                    suppliers.Add(c.SupplierInn);
                if (c.ParticipantsCount.HasValue)
                {
                    participantsSum += c.ParticipantsCount.Value;
                    participantsWithData++;
                }
            }

            stats.TotalContractsValue = totalValue;
            stats.ContractsLast12Months = last12Months;
            stats.AvgSavingsPercent = savingsCount == 0
                ? null
                : Math.Round(savingsSum / savingsCount, 2);
            stats.UniqueSuppliersCount = suppliers.Count;
            stats.ContractsWithoutSavingsPercent = total > 0
                ? Math.Round((decimal)zeroSavings / total * 100m, 2)
                : 0m;
            stats.SmpContractsCount = smp;
            stats.SmpContractsPercent = Math.Round((decimal)smp / total * 100m, 2);
            stats.TerminatedContractsCount = terminated;
            stats.TerminatedContractsPercent = Math.Round((decimal)terminated / total * 100m, 2);
            stats.AvgContractValue = finalPriceCount == 0
                ? null
                : Math.Round(finalPriceSum / finalPriceCount, 2);
            stats.AvgParticipantsPerContract = participantsWithData == 0
                ? null
                : Math.Round((decimal)participantsSum / participantsWithData, 2);

            stats.TopSuppliersJson = SerializeTopSuppliers(contracts);
            stats.TopOkpdJson = SerializeTopOkpd(contracts);

            return stats;
        }

        private static string? SerializeTopSuppliers(IReadOnlyList<Contract> contracts)
        {
            // Группируем по SupplierInn, сортируем по сумме FinalPrice убыванию.
            // SupplierName берётся первый встречный — между recalc'ами может
            // меняться, если zakupki правит наименование, это не критично.
            var top = contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.SupplierInn))
                .GroupBy(c => c.SupplierInn!, StringComparer.OrdinalIgnoreCase)
                .Select(g => new TopSupplier
                {
                    Inn = g.Key,
                    Name = g.Select(c => c.SupplierName)
                            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                    Count = g.Count(),
                    TotalValue = Math.Round(g.Sum(c => c.FinalPrice ?? 0m), 2)
                })
                .OrderByDescending(s => s.TotalValue)
                .ThenByDescending(s => s.Count)
                .Take(5)
                .ToList();

            return top.Count == 0 ? null : JsonSerializer.Serialize(top, JsonOptions);
        }

        private static string? SerializeTopOkpd(IReadOnlyList<Contract> contracts)
        {
            // Топ-ОКПД по числу контрактов (а не по сумме) — характеризует
            // "что заказчик покупает чаще всего", это важнее для AI-описания
            // чем "куда уходят самые крупные деньги".
            var top = contracts
                .Where(c => !string.IsNullOrWhiteSpace(c.OkpdCode))
                .GroupBy(c => c.OkpdCode!)
                .Select(g => new TopOkpd
                {
                    Code = g.Key,
                    Name = g.Select(c => c.OkpdName)
                            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                    Count = g.Count(),
                    TotalValue = Math.Round(g.Sum(c => c.FinalPrice ?? 0m), 2)
                })
                .OrderByDescending(o => o.Count)
                .ThenByDescending(o => o.TotalValue)
                .Take(5)
                .ToList();

            return top.Count == 0 ? null : JsonSerializer.Serialize(top, JsonOptions);
        }

        private sealed class TopSupplier
        {
            public string Inn { get; set; } = null!;
            public string? Name { get; set; }
            public int Count { get; set; }
            public decimal TotalValue { get; set; }
        }

        private sealed class TopOkpd
        {
            public string Code { get; set; } = null!;
            public string? Name { get; set; }
            public int Count { get; set; }
            public decimal TotalValue { get; set; }
        }
    }
}
