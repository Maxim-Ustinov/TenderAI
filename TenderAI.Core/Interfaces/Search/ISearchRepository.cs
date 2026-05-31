using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ISearchRepository
    {
        void Add(SearchProfile searchProfile);
        List<SearchProfile> GetByUserId(Guid userId);
        void Delete(Guid id, Guid userId);
        SearchProfile Update(SearchProfile profile);
        SearchProfile? GetByIdForUser(Guid id, Guid userId);
    }
}