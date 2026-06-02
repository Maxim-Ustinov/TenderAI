namespace TenderAI.Core.DTOs
{
    // Stable versioned payload for Customer Analytics v2.
    // Stored later as JSON in CustomerProfileStats and returned to Flutter as typed DTO.
    public class CustomerAnalyticsSnapshot
    {
        public const int CurrentVersion = 1;

        public int Version { get; set; } = CurrentVersion;
        public DateTime CalculatedAt { get; set; }
        public CustomerAnalyticsDataCompleteness DataCompleteness { get; set; } = new();

        public List<CustomerMonthlyPoint> ContractDynamics { get; set; } = [];
        public List<CustomerBreakdownItem> LawBreakdown { get; set; } = [];
        public List<CustomerBreakdownItem> StageBreakdown { get; set; } = [];
        public List<CustomerBreakdownItem> ProcurementMethodBreakdown { get; set; } = [];
        public List<CustomerBreakdownItem> ProcurementTypeBreakdown { get; set; } = [];
        public List<CustomerSavingsBucket> SavingsHistogram { get; set; } = [];
        public List<CustomerSupplierAnalyticsItem> Suppliers { get; set; } = [];
        public List<CustomerOkpdAnalyticsItem> OkpdGroups { get; set; } = [];
        public List<CustomerRegionItem> SupplierRegions { get; set; } = [];
    }

    public class CustomerAnalyticsDataCompleteness
    {
        public int TotalContracts { get; set; }
        public int DetailsParsedContracts { get; set; }
        public int ContractsWithSavingsPercent { get; set; }
        public int ContractsWithSupplier { get; set; }
        public decimal DetailsParsedPercent { get; set; }
        public decimal SavingsCoveragePercent { get; set; }
        public decimal SupplierCoveragePercent { get; set; }
        public bool IsComplete { get; set; }
        public DateTime? StatsCompletedAt { get; set; }
    }

    public class CustomerMonthlyPoint
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public int Count { get; set; }
        public decimal TotalValue { get; set; }
    }

    public class CustomerBreakdownItem
    {
        public string Key { get; set; } = null!;
        public string Label { get; set; } = null!;
        public int Count { get; set; }
        public decimal TotalValue { get; set; }
        public decimal CountPercent { get; set; }
        public decimal ValuePercent { get; set; }
    }

    public class CustomerSavingsBucket
    {
        public string Key { get; set; } = null!;
        public string Label { get; set; } = null!;
        public decimal? FromPercent { get; set; }
        public decimal? ToPercent { get; set; }
        public int Count { get; set; }
        public decimal Percent { get; set; }
        public decimal TotalValue { get; set; }
    }

    public class CustomerSupplierAnalyticsItem
    {
        public string Inn { get; set; } = null!;
        public string? Name { get; set; }
        public int Count { get; set; }
        public decimal TotalValue { get; set; }
        public decimal ValueSharePercent { get; set; }
    }

    public class CustomerOkpdAnalyticsItem
    {
        public string Code { get; set; } = null!;
        public string? Name { get; set; }
        public int Count { get; set; }
        public decimal TotalValue { get; set; }
        public decimal ValueSharePercent { get; set; }
    }

    // #11 «География поставщиков»: распределение поставщиков заказчика по регионам
    // (код субъекта РФ из первых 2 цифр ИНН) — по количеству поставщиков и сумме.
    public class CustomerRegionItem
    {
        public string Code { get; set; } = null!;   // "24"
        public string Name { get; set; } = null!;    // "Красноярский край"
        public int SupplierCount { get; set; }        // уникальных поставщиков
        public int ContractCount { get; set; }
        public decimal TotalValue { get; set; }
        public decimal SupplierSharePercent { get; set; } // доля от всех поставщиков
        public decimal ValueSharePercent { get; set; }    // доля от всей суммы
    }
}
