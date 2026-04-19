using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ISavedRepository
    {
        SavedTender Add(Guid userId, Guid tenderId);
        void Delete(Guid userId, Guid tenderId);
        List<Tender> GetByUserId(Guid userId);
        bool Exists(Guid userId, Guid tenderId);
    }
}