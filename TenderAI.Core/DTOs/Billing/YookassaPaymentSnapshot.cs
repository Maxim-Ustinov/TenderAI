namespace TenderAI.Core.DTOs
{
    public class YookassaPaymentSnapshot
    {
        public string Id { get; set; } = "";
        public string Status { get; set; } = "";
        public string? ConfirmationUrl { get; set; }
        public bool Paid { get; set; }
    }
}
