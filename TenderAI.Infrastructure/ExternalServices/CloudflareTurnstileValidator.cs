using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class CloudflareTurnstileValidator : ICaptchaValidator
    {
        private const string VerifyUrl =
            "https://challenges.cloudflare.com/turnstile/v0/siteverify";

        private readonly HttpClient _http;
        private readonly IConfiguration _cfg;
        private readonly ILogger<CloudflareTurnstileValidator> _log;

        public CloudflareTurnstileValidator(
            HttpClient http,
            IConfiguration cfg,
            ILogger<CloudflareTurnstileValidator> log)
        {
            _http = http;
            _cfg = cfg;
            _log = log;
        }

        public async Task<bool> Validate(string token, string? userIp)
        {
            var secret = _cfg["Turnstile:SecretKey"];
            if (string.IsNullOrWhiteSpace(secret))
            {
                _log.LogWarning("Turnstile:SecretKey not configured — captcha disabled");
                return true; // dev fallback пока ключ не настроен
            }

            if (string.IsNullOrWhiteSpace(token)) return false;

            try
            {
                var form = new Dictionary<string, string>
                {
                    ["secret"] = secret,
                    ["response"] = token,
                };
                if (!string.IsNullOrEmpty(userIp))
                    form["remoteip"] = userIp;

                using var content = new FormUrlEncodedContent(form);
                using var resp = await _http.PostAsync(VerifyUrl, content);
                if (!resp.IsSuccessStatusCode)
                {
                    _log.LogWarning("Turnstile verify HTTP {Code}", resp.StatusCode);
                    return false;
                }
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var success = doc.RootElement.TryGetProperty("success", out var s)
                              && s.GetBoolean();
                if (!success && doc.RootElement.TryGetProperty("error-codes", out var errs))
                {
                    _log.LogWarning("Turnstile rejected: {Errs}", errs.ToString());
                }
                return success;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Turnstile validate failed");
                return false;
            }
        }
    }
}
