using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text;

namespace TenderAI.Core.Services
{
    public class AuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IConfiguration _configuration;
        public AuthService(IUserRepository userRepository, IConfiguration configuration)
        {
            _userRepository = userRepository;
            _configuration = configuration;
        }
        public AuthResult Register(string email, string name, string password)
        {
            var existing = _userRepository.GetByEmail(email);
            if (existing != null)
            throw new Exception("Email already exists");
            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                Name = name,
                NotificationsEnabled = true,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                CreatedAt = DateTime.UtcNow
            };
            _userRepository.Add(user);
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

            if (BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                return new AuthResult
                {
                    Token = GenerateToken(user),
                    User = user
                };
            }
            else
            {
                return null;
            }
        }

        private string GenerateToken(User user)
        {
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim("email", user.Email)
            };

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                claims: claims,
                expires: DateTime.UtcNow.AddHours(1),
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}