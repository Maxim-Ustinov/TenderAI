namespace TenderAI.Core.Interfaces
{
    public interface IEmailSender
    {
        Task SendVerificationCode(string email, string code);
    }
}
