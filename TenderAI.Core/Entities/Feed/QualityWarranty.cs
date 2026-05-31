namespace TenderAI.Core.Entities
{
    // Требования к гарантии качества товара, работы, услуги (44-ФЗ).
    // Owned-entity внутри Tender.
    public class QualityWarranty
    {
        public bool? Required { get; set; }
        public string? Period { get; set; }                // "не менее 12 месяцев"
        public string? ServiceInfo { get; set; }           // "определено контрактом"
        public string? ProducerRequirements { get; set; }  // "не менее 12 месяцев"
    }
}
