using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.Memory;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Services;

namespace TenderAI.API.Auth
{
    // Проверка claim "tver" из JWT против актуального User.TokenVersion в БД.
    // Если claim отсутствует или не совпадает с актуальным значением — context.Fail
    // с маркером "session_revoked", который OnChallenge превращает в 401 c body
    // {"reason":"session_revoked"}.
    //
    // Кэшируем TokenVersion на 60 секунд: TTL выбран как баланс между нагрузкой
    // на БД (без кэша — 1 запрос на каждый authed-вызов) и моментальностью
    // вытеснения. Сразу после успешного login AuthService удаляет ключ из кэша,
    // чтобы старое устройство получило 401 на ближайшем же запросе без ожидания
    // истечения TTL.
    public class TokenVersionValidator
    {
        private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

        private readonly IMemoryCache _cache;
        private readonly IUserRepository _users;

        public TokenVersionValidator(IMemoryCache cache, IUserRepository users)
        {
            _cache = cache;
            _users = users;
        }

        public async Task ValidateAsync(TokenValidatedContext context)
        {
            var principal = context.Principal;
            if (principal == null)
            {
                context.Fail("invalid_principal");
                return;
            }

            var userIdRaw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdRaw, out var userId))
            {
                context.Fail("invalid_user");
                return;
            }

            // Отсутствующий или невалидный claim → 0 (совпадает с дефолтом TokenVersion
            // у существующих до миграции юзеров — их JWT остаются валидны).
            var tverRaw = principal.FindFirstValue("tver");
            if (!int.TryParse(tverRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tverFromClaim))
            {
                tverFromClaim = 0;
            }

            // GetOrCreateAsync + GetByIdAsync: на промахе кэша делаем НЕблокирующий
            // запрос к БД (раньше синхронный GetById внутри async-события занимал
            // поток пула на каждый промах — риск истощения пула на холодном кэше).
            var currentVersion = await _cache.GetOrCreateAsync(
                AuthService.TokenVersionCacheKey(userId),
                async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = CacheTtl;
                    var user = await _users.GetByIdAsync(userId);
                    // null → юзер удалён. Возвращаем -1, чтобы любой JWT этого
                    // юзера провалил сверку и получил 401.
                    return user?.TokenVersion ?? -1;
                });

            if (currentVersion != tverFromClaim)
            {
                context.Fail("session_revoked");
            }
        }
    }
}
