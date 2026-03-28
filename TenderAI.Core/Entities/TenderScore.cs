namespace TenderAI.Core.Entities
{
    public class TenderScore
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }
        public string? Profitability { get; set; }
        public string? Competition { get; set; }
        public string? WinChance { get; set; }
        public string? Reasoning { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}