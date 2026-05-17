namespace TenderAI.Core.Entities
{
    // Условия контракта (44-ФЗ секция "Условия контракта").
    // Owned-entity внутри Tender.
    public class ContractConditions
    {
        // "Российская Федерация, край Красноярский, г. Ачинск 3-й микрорайон..."
        public string? DeliveryPlace { get; set; }

        // "Предусмотрена возможность одностороннего отказа..." → Да/Нет
        public bool? UnilateralRefusal { get; set; }
    }
}
