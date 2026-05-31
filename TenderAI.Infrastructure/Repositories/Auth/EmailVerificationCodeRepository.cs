using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class EmailVerificationCodeRepository : IEmailVerificationCodeRepository
    {
        private readonly AppDbContext _db;

        public EmailVerificationCodeRepository(AppDbContext db)
        {
            _db = db;
        }

        public async Task<EmailVerificationCode?> GetActiveByEmail(string email)
        {
            var now = DateTime.UtcNow;
            return await _db.EmailVerificationCodes
                .Where(c => c.Email == email
                    && c.ExpiresAt > now
                    && c.AttemptsLeft > 0)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public async Task DeleteByEmail(string email)
        {
            await _db.EmailVerificationCodes
                .Where(c => c.Email == email)
                .ExecuteDeleteAsync();
        }

        public async Task Add(EmailVerificationCode code)
        {
            _db.EmailVerificationCodes.Add(code);
            await _db.SaveChangesAsync();
        }

        public async Task<int> DecrementAttempts(Guid id)
        {
            return await _db.EmailVerificationCodes
                .Where(c => c.Id == id && c.AttemptsLeft > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(
                    c => c.AttemptsLeft,
                    c => c.AttemptsLeft - 1));
        }

        public async Task DeleteById(Guid id)
        {
            await _db.EmailVerificationCodes
                .Where(c => c.Id == id)
                .ExecuteDeleteAsync();
        }

        public async Task<int> DeleteExpired()
        {
            var now = DateTime.UtcNow;
            return await _db.EmailVerificationCodes
                .Where(c => c.ExpiresAt < now || c.AttemptsLeft <= 0)
                .ExecuteDeleteAsync();
        }
    }
}
