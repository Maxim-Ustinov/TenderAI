using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace TenderAI.Infrastructure.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly AppDbContext _db;
        public UserRepository(AppDbContext db)
        {
            _db = db;
        }
        public void Add(User user)
        {
            _db.Users.Add(user);
            _db.SaveChanges();
        }

        public User? GetByEmail(string email)
        {
            return _db.Users.FirstOrDefault(u => u.Email == email);
        }

        public User? GetById(Guid userId)
        {
            return _db.Users.FirstOrDefault(u => u.Id == userId);
        }

        public Task<User?> GetByIdAsync(Guid userId)
        {
            return _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        }

        public void Update(User user)
        {
            _db.Users.Update(user);
            _db.SaveChanges();
        }

        public async Task DeleteAccountAsync(Guid userId, string email)
        {
            await using var tx = await _db.Database.BeginTransactionAsync();

            var profileIds = await _db.SearchProfiles
                .Where(p => p.UserId == userId)
                .Select(p => p.Id)
                .ToListAsync();

            if (profileIds.Count > 0)
            {
                await _db.PersonalTenderScores
                    .Where(s => profileIds.Contains(s.ProfileId))
                    .ExecuteDeleteAsync();
            }

            await _db.Alerts
                .Where(a => a.UserId == userId)
                .ExecuteDeleteAsync();

            await _db.SavedTenders
                .Where(s => s.UserId == userId)
                .ExecuteDeleteAsync();

            await _db.Payments
                .Where(p => p.UserId == userId)
                .ExecuteDeleteAsync();

            await _db.SearchProfiles
                .Where(p => p.UserId == userId)
                .ExecuteDeleteAsync();

            await _db.EmailVerificationCodes
                .Where(c => c.Email == email)
                .ExecuteDeleteAsync();

            await _db.Users
                .Where(u => u.Id == userId)
                .ExecuteDeleteAsync();

            await tx.CommitAsync();
        }
    }
}
