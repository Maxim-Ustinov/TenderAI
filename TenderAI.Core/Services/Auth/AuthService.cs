using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public class AuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IConfiguration _configuration;
        private readonly ISearchRepository _searchRepository;
        private readonly EmailVerificationService _emailVerification;
        private readonly IMemoryCache _cache;

        // Ключ кэша актуального TokenVersion для конкретного пользователя.
        // Используется и здесь (для invalidate на логине), и в JwtBearerEvents
        // (для проверки claim "tver" в каждом authed-запросе).
        public static string TokenVersionCacheKey(Guid userId) => $"user-tver:{userId}";

        public AuthService(
            IUserRepository userRepository,
            IConfiguration configuration,
            ISearchRepository searchRepository,
            EmailVerificationService emailVerification,
            IMemoryCache cache)
        {
            _userRepository = userRepository;
            _configuration = configuration;
            _searchRepository = searchRepository;
            _emailVerification = emailVerification;
            _cache = cache;
        }

        public async Task<AuthResult> Register(string email, string name, string password, string code)
        {
            email = email.Trim().ToLowerInvariant();

            var existing = _userRepository.GetByEmail(email);
            if (existing != null)
                throw new Exception("Email already exists");

            var verifyResult = await _emailVerification.VerifyCode(email, code);
            if (!verifyResult.Success)
                throw new InvalidCodeException(verifyResult.Error ?? "wrong_code", verifyResult.AttemptsLeft);

            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                Name = name,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                CreatedAt = DateTime.UtcNow
            };
            _userRepository.Add(user);
            _searchRepository.Add(new SearchProfile
            {
                Name = "Все тендеры",
                Id = Guid.NewGuid(),
                UserId = user.Id,
                RawQuery = "Все тендеры",
                ParsedParams = "{\"keywords\":[],\"regionCodes\":[],\"stage\":[],\"lawType\":[],\"minProfitability\":null,\"priceFrom\":null,\"priceTo\":null}",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
            return new AuthResult
            {
                Token = GenerateToken(user),
                User = user
            };
        }

        public AuthResult Login(string email, string password)
        {
            var user = _userRepository.GetByEmail(email);
            if (user == null)
            {
                return null;
            }

            if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                return null;
            }

            // Single-session: инкрементируем TokenVersion, чтобы все ранее
            // выданные JWT этого юзера (на других устройствах) стали невалидны.
            // Cache invalidate — чтобы JwtBearerEvents.OnTokenValidated на
            // следующем запросе со старого устройства сразу увидел новую
            // версию из БД, без ожидания TTL.
            user.TokenVersion++;
            _userRepository.Update(user);
            _cache.Remove(TokenVersionCacheKey(user.Id));

            return new AuthResult
            {
                Token = GenerateToken(user),
                User = user
            };
        }

        // Явный выход: отзываем текущую сессию на сервере. Логика та же, что в
        // блоке single-session у Login — инкремент TokenVersion делает уже
        // выданный JWT невалидным (его claim "tver" отстаёт от БД), сброс кэша
        // даёт 401 session_revoked на ближайшем же запросе со старым токеном.
        public void Logout(Guid userId)
        {
            var user = _userRepository.GetById(userId);
            if (user == null) return;

            user.TokenVersion++;
            _userRepository.Update(user);
            _cache.Remove(TokenVersionCacheKey(user.Id));
        }

        public async Task<DeleteAccountResult> DeleteAccount(Guid userId, string? password, string? confirmation)
        {
            var user = _userRepository.GetById(userId);
            if (user == null) return DeleteAccountResult.NotFound;

            var passwordOk =
                !string.IsNullOrWhiteSpace(password)
                && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);

            var confirmationOk =
                string.Equals(
                    confirmation?.Trim(),
                    "Подтверждаю",
                    StringComparison.OrdinalIgnoreCase);

            if (!passwordOk && !confirmationOk)
                return DeleteAccountResult.InvalidConfirmation;

            await _userRepository.DeleteAccountAsync(userId, user.Email);
            return DeleteAccountResult.Deleted;
        }

        private string GenerateToken(User user)
        {
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim("email", user.Email),
                // tver = User.TokenVersion. Сверяется в JwtBearerEvents.OnTokenValidated
                // против актуального значения из БД/кэша — несовпадение = 401 session_revoked.
                new Claim("tver", user.TokenVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))
            };

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                claims: claims,
                expires: DateTime.UtcNow.AddDays(7),
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    public enum DeleteAccountResult
    {
        Deleted,
        NotFound,
        InvalidConfirmation
    }
}
