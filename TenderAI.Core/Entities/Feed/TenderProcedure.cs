namespace TenderAI.Core.Entities
{
    public class TenderProcedure
    {
        public DateTime? ApplicationStartAt { get; set; }
        public DateTime? ApplicationDeadline { get; set; }
        public DateTime? ProposalDate { get; set; }
        public DateTime? DeterminingSupplierTime { get; set; }
        // На 223-ФЗ — отдельное поле "Место подведения итогов" (адрес комиссии).
        // На 44-ФЗ обычно не указывается отдельно (по умолчанию — адрес заказчика) → null.
        public string? ResultsLocation { get; set; }
    }
}