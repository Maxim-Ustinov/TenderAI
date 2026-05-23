namespace TenderAI.Core.Interfaces
{
    public interface IEmailSender
    {
        Task SendVerificationCode(string email, string code);
        Task SendAsync(string email, string subject, string textBody, string? htmlBody = null);
    }
}
