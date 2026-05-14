using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;

namespace TenderAI.Core.Services
{
    public class EmailVerificationService
    {
        private const int CODE_LENGTH = 6;
        private const int CODE_TTL_MINUTES = 5;
        private const int RESEND_COOLDOWN_SECONDS = 60;
        private const int MAX_ATTEMPTS = 5;

        private readonly IEmailVerificationCodeRepository _repo;
        private readonly IEmailSender _sender;
        private readonly ILogger<EmailVerificationService> _log;

        public EmailVerificationService(
            IEmailVerificationCodeRepository repo,
            IEmailSender sender,
            ILogger<EmailVerificationService> log)
        {
            _repo = repo;
            _sender = sender;
            _log = log;
        }

        public async Task<SendCodeResult> SendCode(string email)
        {
            email = email.Trim().ToLowerInvariant();

            var existing = await _repo.GetActiveByEmail(email);
            if (existing != null)
            {
                var sinceCreated = DateTime.UtcNow - existing.CreatedAt;
                if (sinceCreated.TotalSeconds < RESEND_COOLDOWN_SECONDS)
                {
                    var waitSec = RESEND_COOLDOWN_SECONDS - (int)sinceCreated.TotalSeconds;
                    return SendCodeResult.TooSoon(waitSec);
                }
            }

            await _repo.DeleteByEmail(email);

            var code = GenerateCode();
            var entity = new EmailVerificationCode
            {
                Id = Guid.NewGuid(),
                Email = email,
                CodeHash = BCrypt.Net.BCrypt.HashPassword(code),
                ExpiresAt = DateTime.UtcNow.AddMinutes(CODE_TTL_MINUTES),
                AttemptsLeft = MAX_ATTEMPTS,
                CreatedAt = DateTime.UtcNow,
            };
            await _repo.Add(entity);

            try
            {
                await _sender.SendVerificationCode(email, code);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "SMTP send failed for {Email}", email);
                await _repo.DeleteById(entity.Id);
                return SendCodeResult.SendFailed();
            }

            return SendCodeResult.Ok();
        }

        public async Task<VerifyResult> VerifyCode(string email, string code)
        {
            email = email.Trim().ToLowerInvariant();

            var entry = await _repo.GetActiveByEmail(email);
            if (entry == null) return VerifyResult.NotFoundOrExpired();

            if (!BCrypt.Net.BCrypt.Verify(code, entry.CodeHash))
            {
                await _repo.DecrementAttempts(entry.Id);
                return VerifyResult.Wrong(entry.AttemptsLeft - 1);
            }

            await _repo.DeleteById(entry.Id);
            return VerifyResult.Ok();
        }

        private static string GenerateCode()
        {
            var bytes = RandomNumberGenerator.GetBytes(4);
            var num = BitConverter.ToUInt32(bytes, 0) % 1_000_000;
            return num.ToString($"D{CODE_LENGTH}");
        }
    }

    public class SendCodeResult
    {
        public bool Success { get; private set; }
        public int? RetryAfterSeconds { get; private set; }
        public string? Error { get; private set; }

        public static SendCodeResult Ok() => new() { Success = true };
        public static SendCodeResult TooSoon(int seconds) =>
            new() { Success = false, RetryAfterSeconds = seconds, Error = "too_soon" };
        public static SendCodeResult SendFailed() =>
            new() { Success = false, Error = "send_failed" };
    }

    public class VerifyResult
    {
        public bool Success { get; private set; }
        public int? AttemptsLeft { get; private set; }
        public string? Error { get; private set; }

        public static VerifyResult Ok() => new() { Success = true };
        public static VerifyResult Wrong(int attemptsLeft) =>
            new() { Success = false, AttemptsLeft = attemptsLeft, Error = "wrong_code" };
        public static VerifyResult NotFoundOrExpired() =>
            new() { Success = false, Error = "expired_or_missing" };
    }
}
