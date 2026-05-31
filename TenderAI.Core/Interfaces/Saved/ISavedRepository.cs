using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ISavedRepository
    {
        void AddTender (SavedTender savedTender);
        void Delete(Guid userId, Guid tenderId);
        List<SavedTender> GetByUserId(Guid userId);
        bool Exists(Guid userId, Guid tenderId);
    }
}