namespace TenderAI.Core.Entities
{
    public class Payment
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public User? User { get; set; }
        public string Provider { get; set; } = "yookassa";
        public string ProductCode { get; set; } = "pro_month";
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "RUB";
        public string Status { get; set; } = "pending";
        public string? YukassaPaymentId { get; set; }
        public string? ConfirmationUrl { get; set; }
        public string? IdempotenceKey { get; set; }
        public string? RawWebhookJson { get; set; }
        public DateTime? PaidAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
