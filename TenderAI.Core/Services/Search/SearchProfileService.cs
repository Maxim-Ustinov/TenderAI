using System.Text.Json;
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

    // Free-юзер пытается сохранить профиль с несколькими regionCodes.
    // Симметрично SearchProfileLimitException, но отдельный тип, чтобы
    // SearchController вернул понятный код и сообщение.
    public class RegionCodesLimitException : Exception
    {
        public RegionCodesLimitException(int limit)
            : base($"Выбор нескольких регионов доступен только для PRO-статуса (лимит Free — {limit}).")
        {
            Limit = limit;
        }

        public int Limit { get; }
    }

    public class NotificationProfileLimitException : Exception
    {
        public NotificationProfileLimitException(int limit)
            : base($"Уведомления в Free доступны только для {limit} профиля поиска.")
        {
            Limit = limit;
        }

        public int Limit { get; }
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
            if (profileDTO.ParsedParams != null)
            {
                EnforceRegionCodesLimit(profileDTO.ParsedParams, hasActivePro);
                profile.ParsedParams = profileDTO.ParsedParams;
            }
            // Уведомления трогаем ТОЛЬКО если поле пришло в DTO — иначе настройка
            // сбрасывалась бы при любом редактировании профиля (смена имени/фильтров).
            // Free может включить уведомления на один профиль; Pro — на все профили.
            if (profileDTO.NotificationsEnabled.HasValue)
            {
                var enabled = profileDTO.NotificationsEnabled.Value;
                if (enabled && !hasActivePro && !profile.NotificationsEnabled)
                {
                    var hasOtherEnabledProfile = _searchRepository
                        .GetByUserId(userId)
                        .Any(p => p.Id != profile.Id && p.NotificationsEnabled);
                    if (hasOtherEnabledProfile)
                        throw new NotificationProfileLimitException(1);
                }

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

        // Парсит JSON ParsedSearchParams и кидает RegionCodesLimitException,
        // если Free-юзер пытается сохранить больше регионов, чем FreeRegionCodesLimit.
        // На невалидном JSON молча пропускаем — пусть остальной пайплайн валидации
        // решает что с ним делать.
        private static void EnforceRegionCodesLimit(string parsedParamsJson, bool hasActivePro)
        {
            if (hasActivePro) return;
            ParsedSearchParams? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<ParsedSearchParams>(
                    parsedParamsJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return;
            }
            if (parsed?.RegionCodes != null && parsed.RegionCodes.Count > PlanLimits.FreeRegionCodesLimit)
                throw new RegionCodesLimitException(PlanLimits.FreeRegionCodesLimit);
        }
    }
}
