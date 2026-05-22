using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.DTOs;
using TenderAI.Core.Constants;

namespace TenderAI.Core.Services
{
    public class SearchProfileLimitException : Exception
    {
        public SearchProfileLimitException(int limit, bool isPro)
            : base(isPro
                ? $"Достигнут лимит профилей поиска: {limit}."
                : "Создание более одного профиля поиска доступно только для PRO-статуса.")
        {
            Limit = limit;
            IsPro = isPro;
        }

        public int Limit { get; }
        public bool IsPro { get; }
    }

    public class SearchProfileService
    {
        private readonly ISearchRepository _searchRepository;
        private readonly IUserRepository _userRepository;
        public SearchProfileService(
            ISearchRepository searchRepository,
            IUserRepository userRepository)
        {
            _searchRepository = searchRepository;
            _userRepository = userRepository;
        }
        public SearchProfile CreateProfile(Guid userId, string name)
        {
            var user = _userRepository.GetById(userId);
            var isPro = PlanLimits.HasActivePro(user);
            var limit = isPro
                ? PlanLimits.ProSearchProfileLimit
                : PlanLimits.FreeSearchProfileLimit;

            var existingCount = _searchRepository.GetByUserId(userId).Count;
            if (existingCount >= limit)
                throw new SearchProfileLimitException(limit, isPro);

            var createProfile = new SearchProfile
            {
                Name = name,
                Id = Guid.NewGuid(),
                RawQuery = name,
                ParsedParams = "{\"keywords\":[],\"regionCodes\":[],\"stage\":[],\"lawType\":[],\"minProfitability\":null,\"priceFrom\":null,\"priceTo\":null}",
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

        public SearchProfile? UpdateProfile(Guid id, UpdateSearchProfileDTO profileDTO, Guid userId)
        {
            var profile = _searchRepository.GetByIdForUser(id, userId);
            if (profile == null) return null;
            var user = _userRepository.GetById(userId);
            var hasActivePro = PlanLimits.HasActivePro(user);
            profile.Name = profileDTO.Name ?? profile.Name;
            profile.ParsedParams = profileDTO.ParsedParams ?? profile.ParsedParams;
            // Уведомления трогаем ТОЛЬКО если поле пришло в DTO — иначе у PRO-юзера
            // настройка сбрасывалась бы при любом редактировании профиля (смена
            // имени/фильтров). Для Free принудительно false — это PRO-фича.
            if (profileDTO.NotificationsEnabled.HasValue)
            {
                var enabled = hasActivePro && profileDTO.NotificationsEnabled.Value;
                // Отсечка флуда: при включении (false→true) запоминаем момент.
                // NotificationJob шлёт только тендеры, опубликованные после него.
                if (enabled && !profile.NotificationsEnabled)
                    profile.NotificationsEnabledAt = DateTime.UtcNow;
                else if (!enabled)
                    profile.NotificationsEnabledAt = null;
                profile.NotificationsEnabled = enabled;
            }
            return _searchRepository.Update(profile);
        }
    }
}
