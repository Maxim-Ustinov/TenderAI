namespace TenderAI.Core.Entities
{
    public class TenderScore
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }
        public int Profitability { get; set; }
        public int Competition { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}