namespace TenderAI.Core.Entities
{
    // Лот — часть тендера со своей ценой/ОКПД/условиями.
    // Большинство тендеров имеют ровно 1 лот; крупные многолотовые — 2-10+ лотов.
    // Мы создаём TenderLot даже для одно-лотовых тендеров, чтобы фронт всегда
    // имел tender.lots[] и не было ветвлений «есть лоты / нет лотов».
    public class TenderLot
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }

        public int LotNumber { get; set; }            // 1, 2, 3...
        public string? LotExternalId { get; set; }    // lotId из URL zakupki (для глубокого парсинга lot-info)
        public string? Title { get; set; }

        public decimal? StartPrice { get; set; }      // НМЦК лота
        public string? Currency { get; set; }

        public bool? IsCentralized { get; set; }      // централизованная закупка (Да/Нет)

        // ОКПД2 — классификация товара/услуги (используется для матчинга с профилем поставщика)
        public string? OkpdCode { get; set; }         // "21.20.10.114"
        public string? OkpdDescription { get; set; }

        // ОКВЭД2 — классификация деятельности поставщика
        public string? OkvedCode { get; set; }        // "46.46.1"
        public string? OkvedDescription { get; set; }

        // Детали объекта закупки (44-ФЗ ea20 — из таблицы purchaseObjectTruTable;
        // 223-ФЗ — пока null, требует доп. парсинг lot-info.html)
        public string? Unit { get; set; }              // "Штука", "Литр", "Час"
        public decimal? Quantity { get; set; }         // 7.00
        public decimal? PricePerUnit { get; set; }     // 16016.00
        public string? DetailedDescription { get; set; } // КТРУ-характеристики ("эффективность не менее 99,9%, ...")

        // true — к позиции применён нац. режим (запрет/ограничение закупки импортных товаров).
        // Признак: help-icon с tooltip про запрет/ограничение в ячейке кода позиции.
        public bool? HasNationalRegime { get; set; }

        public List<TenderPurchaseObject> PurchaseObjects { get; set; } = [];

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
