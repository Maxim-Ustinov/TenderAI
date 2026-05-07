using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IEmailVerificationCodeRepository
    {
        Task<EmailVerificationCode?> GetActiveByEmail(string email);
        Task DeleteByEmail(string email);
        Task Add(EmailVerificationCode code);
        Task<int> DecrementAttempts(Guid id);
        Task DeleteById(Guid id);
        Task<int> DeleteExpired();
    }
}
