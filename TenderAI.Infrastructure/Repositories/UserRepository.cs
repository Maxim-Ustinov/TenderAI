using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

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

        public void UpdateNotifications(Guid userId, bool enabled)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == userId);
            if (user == null) return;
            user.NotificationsEnabled = enabled;
            _db.SaveChanges();
        }

        public List<User> GetUsersWithNotifications()
        {
            return _db.Users.Where(u => u.NotificationsEnabled == true).ToList();
        }

        public User? GetById(Guid userId)
        {
            return _db.Users.FirstOrDefault(u => u.Id == userId);
        }

        public void Update(User user)
        {
            _db.Users.Update(user);
            _db.SaveChanges();
        }
    }
}