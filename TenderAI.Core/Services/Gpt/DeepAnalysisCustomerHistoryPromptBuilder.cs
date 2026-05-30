using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    public static class DeepAnalysisCustomerHistoryPromptBuilder
    {
        public static string Build(CustomerProfileStats? stats)
        {
            if (stats == null)
                return "ИСТОРИЯ ЗАКАЗЧИКА: данных по прошлым контрактам пока нет.";

            if (stats.TotalContracts == 0)
                return "ИСТОРИЯ ЗАКАЗЧИКА: статистика собрана, но контрактов/договоров в базе нет. "
                    + "Это неизвестность, а не негативный сигнал; оценивай customerReliability нейтрально.";

            var advancedSnapshot = GptJson.ParseObject<CustomerAnalyticsSnapshot>(
                stats.AdvancedAnalyticsJson);
            var lines = new List<string>
            {
                $"Всего контрактов/договоров в истории: {stats.TotalContracts}",
                $"За последние 12 месяцев: {stats.ContractsLast12Months}",
                $"Общая сумма контрактов: {stats.TotalContractsValue:N0} ₽",
                $"Уникальных поставщиков: {stats.UniqueSuppliersCount}",
                $"Контрактов без снижения цены: {stats.ContractsWithoutSavingsPercent:0.##}%",
                $"Доля СМП-контрактов: {stats.SmpContractsPercent:0.##}%",
                $"Расторгнутых/прекращённых контрактов: {stats.TerminatedContractsPercent:0.##}%",
                $"Средний размер контракта: {(stats.AvgContractValue.HasValue ? stats.AvgContractValue.Value.ToString("N0") + " ₽" : "нет данных")}"
            };

            if (stats.AvgSavingsPercent.HasValue)
                lines.Add($"Средний процент снижения цены: {stats.AvgSavingsPercent.Value:0.##}%");
            else
                lines.Add("Средний процент снижения цены: нет данных");

            if (stats.AvgParticipantsPerContract.HasValue)
                lines.Add($"Среднее число участников на контракт: {stats.AvgParticipantsPerContract.Value:0.##}");

            if (stats.ReliabilityScore.HasValue)
                lines.Add($"ReliabilityScore заказчика: {stats.ReliabilityScore.Value}/100 (готовый компонент customerReliability)");

            lines.Add("");
            lines.Add("Расширенная статистика v2:");
            lines.AddRange(SplitLines(CustomerAnalyticsPromptBuilder.Build(advancedSnapshot)));

            if (advancedSnapshot == null)
                AddLegacyTopLists(stats, lines);

            var redFlags = GptJson.ParseArray<string>(stats.RedFlagsJson);
            if (redFlags.Count > 0)
                lines.Add("Красные флаги из истории:\n  • " + string.Join("\n  • ", redFlags));

            if (!string.IsNullOrWhiteSpace(stats.AiSummary))
            {
                lines.Add("");
                lines.Add("Краткий портрет заказчика:");
                lines.Add(stats.AiSummary.Trim());
            }

            return "ИСТОРИЯ ЗАКАЗЧИКА (точные агрегаты по контрактам, используй как baseline):\n"
                + string.Join("\n", lines.Select(l => string.IsNullOrEmpty(l) ? "" : "- " + l));
        }

        private static void AddLegacyTopLists(CustomerProfileStats stats, List<string> lines)
        {
            var topSuppliers = GptJson.ParseArray<TopSupplierLine>(stats.TopSuppliersJson);
            if (topSuppliers.Count > 0)
                lines.Add("Топ поставщиков: " + string.Join("; ",
                    topSuppliers.Select(s =>
                        $"{(string.IsNullOrWhiteSpace(s.Name) ? s.Inn : s.Name)} "
                        + $"({s.Count} контр., {s.TotalValue:N0} ₽)")));

            var topOkpd = GptJson.ParseArray<TopOkpdLine>(stats.TopOkpdJson);
            if (topOkpd.Count > 0)
                lines.Add("Топ ОКПД2: " + string.Join("; ",
                    topOkpd.Select(o =>
                        $"{o.Code}{(string.IsNullOrWhiteSpace(o.Name) ? "" : $" «{o.Name}»")} "
                        + $"({o.Count} контр.)")));
        }

        private static IEnumerable<string> SplitLines(string text)
        {
            return text.Split('\n')
                .Select(line => line.Trim())
                .Where(line => !string.IsNullOrWhiteSpace(line));
        }

        private sealed class TopSupplierLine
        {
            public string Inn { get; set; } = "";
            public string? Name { get; set; }
            public int Count { get; set; }
            public decimal TotalValue { get; set; }
        }

        private sealed class TopOkpdLine
        {
            public string Code { get; set; } = "";
            public string? Name { get; set; }
            public int Count { get; set; }
            public decimal TotalValue { get; set; }
        }
    }
}
