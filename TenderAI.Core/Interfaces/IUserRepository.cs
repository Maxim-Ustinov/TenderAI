using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IUserRepository
    {
        void Add(User user);
        User? GetByEmail(string email);
        User? GetById(Guid userId);
        void Update(User user);
        Task DeleteAccountAsync(Guid userId, string email);
    }
}
