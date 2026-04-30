namespace TenderAI.Core.Entities
{
    public class PersonalTenderScore
    {
        public Guid Id { get; set; }
        public Guid ProfileId { get; set; }
        public SearchProfile? Profile { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }
        public int WinChance { get; set; }
        public string Reasoning { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}