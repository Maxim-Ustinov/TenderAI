namespace TenderAI.Core.Entities
{
    public class ContractPrice
    {
        public decimal? StartPrice { get; set; }
        public string Currency { get; set; } = "РОССИЙСКИЙ РУБЛЬ";
        public string? IKZ { get; set; }
    }
}