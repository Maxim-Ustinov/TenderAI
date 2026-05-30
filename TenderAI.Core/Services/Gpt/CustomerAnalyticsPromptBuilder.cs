using System.Globalization;
using System.Text;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public static class CustomerAnalyticsPromptBuilder
    {
        public static string Build(CustomerAnalyticsSnapshot? snapshot)
        {
            if (snapshot == null)
                return "Расширенная статистика заказчика пока не собрана.";

            var sb = new StringBuilder();
            var c = snapshot.DataCompleteness;
            sb.Append("Готовность данных: ");
            sb.Append(c.IsComplete ? "полная" : "собирается");
            sb.Append("; детали ");
            sb.Append(c.DetailsParsedContracts);
            sb.Append('/');
            sb.Append(c.TotalContracts);
            sb.Append(" (");
            sb.Append(FormatPercent(c.DetailsParsedPercent));
            sb.Append("), снижение ");
            sb.Append(c.ContractsWithSavingsPercent);
            sb.Append('/');
            sb.Append(c.TotalContracts);
            sb.Append(" (");
            sb.Append(FormatPercent(c.SavingsCoveragePercent));
            sb.Append("), поставщики ");
            sb.Append(c.ContractsWithSupplier);
            sb.Append('/');
            sb.Append(c.TotalContracts);
            sb.Append(" (");
            sb.Append(FormatPercent(c.SupplierCoveragePercent));
            sb.AppendLine(").");

            AppendBreakdown(sb, "Законы", snapshot.LawBreakdown);
            AppendBreakdown(sb, "Статусы", snapshot.StageBreakdown.Take(4));
            AppendBreakdown(sb, "Способы закупки", snapshot.ProcurementMethodBreakdown.Take(4));
            AppendBreakdown(sb, "Типы процедур", snapshot.ProcurementTypeBreakdown);
            AppendSavings(sb, snapshot.SavingsHistogram);
            AppendSuppliers(sb, snapshot.Suppliers);
            AppendOkpd(sb, snapshot.OkpdGroups);

            return sb.ToString().Trim();
        }

        private static void AppendBreakdown(
            StringBuilder sb,
            string title,
            IEnumerable<CustomerBreakdownItem> items)
        {
            var top = items.Take(4).ToList();
            if (top.Count == 0) return;

            sb.Append(title);
            sb.Append(": ");
            sb.AppendLine(string.Join("; ", top.Select(i =>
                $"{i.Label}: {i.Count} ({FormatPercent(i.CountPercent)}), {FormatMoney(i.TotalValue)}")));
        }

        private static void AppendSavings(StringBuilder sb, IReadOnlyList<CustomerSavingsBucket> buckets)
        {
            if (buckets.Count == 0) return;

            sb.Append("Снижение цены: ");
            sb.AppendLine(string.Join("; ", buckets.Take(6).Select(b =>
                $"{b.Label}: {b.Count} ({FormatPercent(b.Percent)}), {FormatMoney(b.TotalValue)}")));
        }

        private static void AppendSuppliers(
            StringBuilder sb,
            IReadOnlyList<CustomerSupplierAnalyticsItem> suppliers)
        {
            if (suppliers.Count == 0) return;

            sb.Append("Крупнейшие поставщики: ");
            sb.AppendLine(string.Join("; ", suppliers.Take(5).Select(s =>
            {
                var name = string.IsNullOrWhiteSpace(s.Name) ? $"ИНН {s.Inn}" : s.Name;
                return $"{name}: {s.Count} контр., {FormatMoney(s.TotalValue)}, доля {FormatPercent(s.ValueSharePercent)}";
            })));
        }

        private static void AppendOkpd(
            StringBuilder sb,
            IReadOnlyList<CustomerOkpdAnalyticsItem> okpdGroups)
        {
            if (okpdGroups.Count == 0) return;

            sb.Append("Основные ОКПД: ");
            sb.AppendLine(string.Join("; ", okpdGroups.Take(5).Select(o =>
            {
                var name = string.IsNullOrWhiteSpace(o.Name) ? o.Code : $"{o.Code} {o.Name}";
                return $"{name}: {o.Count} контр., {FormatMoney(o.TotalValue)}, доля {FormatPercent(o.ValueSharePercent)}";
            })));
        }

        private static string FormatMoney(decimal value)
        {
            return value
                .ToString("#,0", CultureInfo.InvariantCulture)
                .Replace(",", " ") + " ₽";
        }

        private static string FormatPercent(decimal value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        }
    }
}
