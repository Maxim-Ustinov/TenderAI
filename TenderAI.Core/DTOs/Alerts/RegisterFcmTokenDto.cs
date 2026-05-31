namespace TenderAI.Core.DTOs
{
    // Тело запроса POST /api/notifications/register-token.
    public class RegisterFcmTokenDto
    {
        public string? Token { get; set; }
    }
}
