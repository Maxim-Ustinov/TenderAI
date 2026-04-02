using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IUserRepository
    {
        void Add(User user);
        User GetByEmail(string email);
        void UpdateNotifications(Guid userId, bool enabled);
        List<User> GetUsersWithNotifications();
    }
}