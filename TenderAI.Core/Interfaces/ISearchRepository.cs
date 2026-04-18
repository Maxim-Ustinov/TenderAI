using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ISearchRepository
    {
        void Add(SearchProfile searchProfile);
        List<SearchProfile> GetByUserId(Guid userId);
        void Delete(Guid id);
        SearchProfile Update(SearchProfile profile);
        SearchProfile? GetById(Guid id);
    }
}