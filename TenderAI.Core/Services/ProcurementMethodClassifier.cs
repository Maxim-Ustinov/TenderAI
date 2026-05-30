namespace TenderAI.Core.Services
{
    public enum ProcurementMethodKind
    {
        Competitive,
        SoleSupplier,
        Unknown
    }

    public static class ProcurementMethodClassifier
    {
        public static ProcurementMethodKind Classify(string? method)
        {
            if (string.IsNullOrWhiteSpace(method))
                return ProcurementMethodKind.Unknown;

            var normalized = Normalize(method);

            if (ContainsAny(normalized,
                    "единственн",
                    "ед. поставщик",
                    "ед поставщик",
                    "закупка у единого поставщика",
                    // Ст. 93 44-ФЗ — статья «закупка у единственного поставщика»
                    // (в т.ч. ч. 12 ст. 93 — малые электронные закупки).
                    "статьи 93",
                    "статья 93",
                    "статье 93",
                    "статьей 93",
                    "ст. 93",
                    "ст.93"))
                return ProcurementMethodKind.SoleSupplier;

            if (ContainsAny(normalized,
                    "неконкурент",
                    "без проведения конкурент"))
                return ProcurementMethodKind.Unknown;

            if (ContainsAny(normalized,
                    "аукцион",
                    "конкурс",
                    "котиров",
                    "предложен",
                    "запрос цен",
                    "конкурентн",
                    "открыт"))
                return ProcurementMethodKind.Competitive;

            return ProcurementMethodKind.Unknown;
        }

        public static string Key(ProcurementMethodKind kind)
        {
            return kind switch
            {
                ProcurementMethodKind.Competitive => "competitive",
                ProcurementMethodKind.SoleSupplier => "soleSupplier",
                _ => "unknown"
            };
        }

        public static string Label(ProcurementMethodKind kind)
        {
            return kind switch
            {
                ProcurementMethodKind.Competitive => "Конкурентные процедуры",
                ProcurementMethodKind.SoleSupplier => "Единственный поставщик",
                _ => "Не классифицировано"
            };
        }

        private static bool ContainsAny(string value, params string[] patterns)
        {
            return patterns.Any(value.Contains);
        }

        private static string Normalize(string value)
        {
            return value.Trim().ToLowerInvariant().Replace('ё', 'е');
        }
    }
}
