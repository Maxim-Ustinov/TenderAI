namespace TenderAI.Core.Entities
{
    public class Alert
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public User? User { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }
        public DateTime SentAt { get; set; }
    }
}