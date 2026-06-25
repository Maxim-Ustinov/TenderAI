namespace TenderAI.Core.DTOs
{
    public class CreateYookassaPaymentResponse
    {
        public Guid PaymentId { get; set; }
        public string? YookassaPaymentId { get; set; }
        public string ConfirmationUrl { get; set; } = "";
        public string Status { get; set; } = "pending";
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "RUB";
    }
}
