using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IUserRepository
    {
        void Add(User user);
        User? GetByEmail(string email);
        User? GetById(Guid userId);
        // Async-версия для hot-path авторизации (TokenVersionValidator): вызывается
        // на каждом authed-запросе при промахе кэша, синхронный GetById блокировал бы
        // поток пула внутри async JWT-события.
        Task<User?> GetByIdAsync(Guid userId);
        void Update(User user);
        Task DeleteAccountAsync(Guid userId, string email);
    }
}
