using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IUserRepository
    {
        void Add(User user);
        User? GetByEmail(string email);
        void UpdateNotifications(Guid userId, bool enabled);
        User? GetById(Guid userId);
        void Update(User user);
        List<User> GetUsersWithNotifications();
    }
}