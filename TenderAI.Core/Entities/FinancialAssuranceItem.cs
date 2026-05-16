namespace TenderAI.Core.Entities
{
    // Финансовое обеспечение закупки — строка одной из таблиц финансирования
    // на детальной странице тендера (44-ФЗ "Информация о сроках исполнения...").
    //
    // Категории:
    //   "total"          — таблица "Финансовое обеспечение закупки (всего)"
    //   "extrabudgetary" — таблица "За счёт внебюджетных средств"
    //   "kvr-244"        — таблица "Детализация по кодам видов расходов", код 244 и т.п.
    //
    // Каждая запись = один (год, категория, сумма). Year = null означает "Последующие годы".
    public class FinancialAssuranceItem
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }

        public string Category { get; set; } = string.Empty;
        public int? Year { get; set; }            // null = "На последующие годы"
        public decimal Amount { get; set; }
    }
}
