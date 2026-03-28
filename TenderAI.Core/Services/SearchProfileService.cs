using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;

namespace TenderAI.Core.Services
{
    public class SearchProfileService
    {
        private readonly ISearchRepository _searchRepository;
        public SearchProfileService(ISearchRepository searchRepository)
        {
            _searchRepository = searchRepository;
        }
        public SearchProfile CreateProfile(Guid userId, string rawQuery)
        {
            var createProfile = new SearchProfile
            {
                Id = Guid.NewGuid(),
                RawQuery = rawQuery,
                ParsedParams = null,
                IsActive = true,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };
            _searchRepository.Add(createProfile);
            return createProfile;
        }
        public List<SearchProfile> GetByUserId(Guid userId)
        {
            var searchProfile = _searchRepository.GetByUserId(userId);
            return searchProfile;
        }

        public void DeleteProfile(Guid id)
        {
            _searchRepository.Delete(id);
        }
    }
}