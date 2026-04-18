using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;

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

        public void DeleteProfile(Guid id, Guid userId)
        {
            _searchRepository.Delete(id);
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
        }

        public SearchProfile UpdateProfile(Guid id, UpdateSearchProfileDTO profileDTO)
        {
            var profile = _searchRepository.GetById(id);
            if(profile == null)
            {
                throw new Exception("Profile not found");
            }
            profile.Name = profileDTO.Name ?? profile.Name;
            profile.ParsedParams = profileDTO.ParsedParams ?? profile.ParsedParams;
            profile.NotificationsEnabled = profileDTO.NotificationsEnabled;
            return _searchRepository.Update(profile);
        }
    }
}


// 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 - OpenAI API KEY