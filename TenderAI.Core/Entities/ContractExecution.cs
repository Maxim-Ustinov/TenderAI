namespace TenderAI.Core.Entities
{
    // Сроки исполнения контракта (44-ФЗ "Информация о сроках исполнения контракта
    // и источниках финансирования"). Owned-entity внутри Tender — храним в той же
    // таблице через OwnsOne.
    public class ContractExecution
    {
        // Описание сроков (общий текст: "Срок исполнения контракта включает приёмку...")
        public string? Description { get; set; }

        // Дата начала исполнения как ТЕКСТ — на zakupki часто пишут "с даты заключения контракта"
        // вместо конкретной даты. Если приходит DateTime — храним в StartDate, иначе в StartDescription.
        public string? StartDescription { get; set; }
        public DateTime? StartDate { get; set; }

        // Дата окончания исполнения (например 30.09.2026)
        public DateTime? EndDate { get; set; }

        // "Закупка за счёт собственных средств организации" → Да/Нет
        public bool? IsOwnFunds { get; set; }
    }
}
