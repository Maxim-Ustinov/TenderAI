namespace TenderAI.Core.Entities
{
    // Требования к участникам и преимущества (44-ФЗ секция "Преимущества, требования к участникам").
    // Owned-entity внутри Tender — храним в той же таблице через OwnsOne.
    //
    // Privileges:  ["Организациям инвалидов по ст. 29 — 15%", "Преимущество СМП по ч. 3 ст. 30 — не установлено"]
    // Requirements: ["Требование по п. 1 ч. 1 ст. 31 Закона № 44-ФЗ", ...]
    // AdditionalInfo: "Декларируем об отсутствии производства закупаемого товара на территории РФ."
    public class ParticipantRequirements
    {
        public string[]? Privileges { get; set; }
        public string[]? Requirements { get; set; }
        public string? AdditionalInfo { get; set; }
    }
}
