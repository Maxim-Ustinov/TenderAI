using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public class SearchProfileService
    {
        private readonly GptService _gptService;
        private readonly ISearchRepository _searchRepository;
        public SearchProfileService(ISearchRepository searchRepository, GptService gptService)
        {
            _searchRepository = searchRepository;
            _gptService = gptService;
        }
        public async Task<SearchProfile> CreateProfile(Guid userId, string rawQuery)
        {
            var createProfile = new SearchProfile
            {
                Name = rawQuery,
                Id = Guid.NewGuid(),
                RawQuery = rawQuery,
                ParsedParams = await _gptService.ParseQuery(rawQuery),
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

        public bool DeleteProfile(Guid id, Guid userId)
        {
            var profile = _searchRepository.GetByIdForUser(id, userId);
            _searchRepository.Delete(id, userId);
            if(!_searchRepository.GetByUserId(userId).Any())
            {
                _searchRepository.Add(new SearchProfile
            {
                Name = "Все тендеры",
                Id = Guid.NewGuid(),
                UserId = userId,
                RawQuery = "Все тендеры",
                ParsedParams = "{\"keywords\":[],\"regionCodes\":[],\"stage\":[],\"lawType\":[],\"minProfitability\":null,\"priceFrom\":null,\"priceTo\":null}",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
            }
            return true;
        }

        public SearchProfile UpdateProfile(Guid id, UpdateSearchProfileDTO profileDTO, Guid userId)
        {
            var profile = _searchRepository.GetByIdForUser(id, userId);
            if (profile == null) return null;
            profile.Name = profileDTO.Name ?? profile.Name;
            profile.ParsedParams = profileDTO.ParsedParams ?? profile.ParsedParams;
            profile.NotificationsEnabled = profileDTO.NotificationsEnabled;
            return _searchRepository.Update(profile);
        }
    }
}


// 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 - OpenAI API KEY