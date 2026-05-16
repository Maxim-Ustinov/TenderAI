namespace TenderAI.Core.Entities
{
    // Электронная торговая площадка (ЭТП), на которой проводится тендер.
    // Owned-entity внутри Tender — храним в той же таблице через OwnsOne.
    // Примеры: "ЭТП ТЭК-Торг" (http://www.tektorg.ru), "АО Сбербанк-АСТ" (http://utp.sberbank-ast.ru).
    public class ElectronicPlatform
    {
        public string? Name { get; set; }
        public string? Url { get; set; }
    }
}
