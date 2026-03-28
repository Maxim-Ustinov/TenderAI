using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IUserRepository
    {
        void Add(User user);
        User GetByEmail(string email);
    }
}