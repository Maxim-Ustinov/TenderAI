namespace TenderAI.Core.Entities
{
    // Обеспечение исполнения контракта (44-ФЗ секция "Обеспечение исполнения контракта").
    // Owned-entity внутри Tender.
    public class ExecutionAssurance
    {
        public bool? Required { get; set; }
        public decimal? Percent { get; set; }          // 10.00 — процент от НМЦК
        public string? Order { get; set; }             // "В соответствии с действующим законодательством..."
        public string? BankDetails { get; set; }       // "р/с 0322..., БИК 010407105, ОКЦ № 3 СибГУ..."
    }
}
