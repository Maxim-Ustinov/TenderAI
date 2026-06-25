namespace TenderAI.Core.DTOs
{
    public class PaymentStatusResponse
    {
        public Guid PaymentId { get; set; }
        public string Status { get; set; } = "";
        public bool IsPro { get; set; }
        public DateTime? ProExpiresAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }
}
