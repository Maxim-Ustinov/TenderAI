using System.Text.Json.Serialization;

namespace TenderAI.Core.Entities
{
    // Строка из "Информация об объекте закупки": ОКПД2/КТРУ, наименование,
    // единица, количество, цена за единицу, стоимость.
    //
    // Храним отдельно от TenderLot, потому что один лот может содержать
    // несколько позиций объекта закупки. Legacy-поля в TenderLot пока оставлены
    // для совместимости с текущим UI и DeepAnalysis.
    public class TenderPurchaseObject
    {
        public Guid Id { get; set; }

        public Guid TenderId { get; set; }
        public Guid TenderLotId { get; set; }

        [JsonIgnore]
        public TenderLot? TenderLot { get; set; }

        public int PositionNumber { get; set; }

        public string? OkpdCode { get; set; }
        public string? OkpdDescription { get; set; }
        public string? KtruCode { get; set; }

        public string? Name { get; set; }
        public string? Unit { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? PricePerUnit { get; set; }
        public decimal? Cost { get; set; }
        public string? DetailedDescription { get; set; }
        public bool? HasNationalRegime { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
