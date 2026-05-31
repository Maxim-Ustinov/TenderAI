namespace TenderAI.Core.Entities
{
    public class Payment
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public User? User { get; set; }
        public decimal Amount { get; set; }
        public string? Status { get; set; }
        public string? YukassaPaymentId { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}