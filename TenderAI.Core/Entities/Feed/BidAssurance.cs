namespace TenderAI.Core.Entities
{
    // Обеспечение заявки (44-ФЗ секция "Обеспечение заявки").
    // НЕ путать с ExecutionAssurance:
    //   BidAssurance       — залог при подаче заявки (замораживается у участника на время торгов).
    //   ExecutionAssurance — обеспечение исполнения контракта (после победы и до сдачи работ).
    //
    // На zakupki размер указывается либо суммой в ₽, либо процентом от НМЦК — храним оба поля
    // (одно из них null в зависимости от того, что в источнике).
    //
    // Owned-entity внутри Tender.
    public class BidAssurance
    {
        public bool? Required { get; set; }
        public decimal? Amount { get; set; }           // 217 000.00 (если указано суммой)
        public decimal? Percent { get; set; }          // 2.00 (если указано процентом)
        public string? Order { get; set; }             // "Обеспечение заявки может предоставляться..."
        public string? BankDetails { get; set; }       // "р/с 0322..., БИК 018209001, ОКЦ № 11 ЮГУ..."
    }
}
