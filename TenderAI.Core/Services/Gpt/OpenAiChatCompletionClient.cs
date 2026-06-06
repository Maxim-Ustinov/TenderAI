using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TenderAI.Core.Services
{
    public class OpenAiChatCompletionClient
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly ILogger<OpenAiChatCompletionClient> _logger;

        public OpenAiChatCompletionClient(
            HttpClient httpClient,
            IConfiguration config,
            ILogger<OpenAiChatCompletionClient> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _logger = logger;
        }

        public async Task<OpenAiChatCompletionResult> CompleteJsonAsync(
            string model,
            IReadOnlyList<OpenAiChatMessage> messages,
            float? temperature = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(model))
                throw new ArgumentException("OpenAI model is required", nameof(model));

            var request = new OpenAiChatCompletionRequest
            {
                Model = model,
                Messages = messages,
                ResponseFormat = new OpenAiResponseFormat { Type = "json_object" },
                Temperature = temperature
            };

            var maxAttempts = int.TryParse(_config["OpenAI:MaxRetryAttempts"], out var configuredAttempts)
                ? configuredAttempts
                : 4;
            maxAttempts = Math.Clamp(maxAttempts, 1, 8);

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                using var response = await _httpClient.PostAsJsonAsync(
                    "chat/completions",
                    request,
                    JsonOptions,
                    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    if (IsRetryable(response) && attempt < maxAttempts)
                    {
                        var delay = GetRetryDelay(response, attempt);
                        _logger.LogWarning(
                            "OpenAI chat completion retry: status={StatusCode}, model={Model}, attempt={Attempt}/{MaxAttempts}, delayMs={DelayMs}, body={Body}",
                            (int)response.StatusCode,
                            model,
                            attempt,
                            maxAttempts,
                            delay.TotalMilliseconds,
                            Truncate(body));

                        await Task.Delay(delay, cancellationToken);
                        continue;
                    }

                    _logger.LogWarning(
                        "OpenAI chat completion failed: status={StatusCode}, model={Model}, body={Body}",
                        (int)response.StatusCode,
                        model,
                        Truncate(body));
                    throw new InvalidOperationException(
                        $"OpenAI chat completion failed: {(int)response.StatusCode} {response.ReasonPhrase}");
                }

                var parsed = JsonSerializer.Deserialize<OpenAiChatCompletionResponse>(
                    body,
                    JsonOptions);
                var content = parsed?.Choices?.FirstOrDefault()?.Message?.Content;
                if (string.IsNullOrWhiteSpace(content))
                    throw new InvalidOperationException("OpenAI response has empty assistant content");

                return new OpenAiChatCompletionResult(
                    content,
                    parsed?.Usage?.PromptTokens,
                    parsed?.Usage?.CompletionTokens,
                    parsed?.Usage?.TotalTokens);
            }

            throw new InvalidOperationException("OpenAI chat completion failed after retries");
        }

        private static string Truncate(string value)
        {
            return value.Length <= 1000 ? value : value[..1000];
        }

        private static bool IsRetryable(HttpResponseMessage response)
        {
            var code = (int)response.StatusCode;
            return code == 429 || code == 500 || code == 502 || code == 503 || code == 504;
        }

        private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
        {
            if (response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
                return CapDelay(delta);

            if (response.Headers.RetryAfter?.Date is { } date)
            {
                var byDate = date - DateTimeOffset.UtcNow;
                if (byDate > TimeSpan.Zero)
                    return CapDelay(byDate);
            }

            return TimeSpan.FromSeconds(Math.Min(60, Math.Pow(2, attempt)));
        }

        private static TimeSpan CapDelay(TimeSpan delay)
        {
            return delay > TimeSpan.FromSeconds(60) ? TimeSpan.FromSeconds(60) : delay;
        }
    }

    public sealed class OpenAiChatMessage
    {
        public OpenAiChatMessage(string role, string content)
        {
            Role = role;
            Content = content;
        }

        public string Role { get; }
        public string Content { get; }
    }

    public sealed record OpenAiChatCompletionResult(
        string Content,
        int? InputTokenCount,
        int? OutputTokenCount,
        int? TotalTokenCount);

    internal sealed class OpenAiChatCompletionRequest
    {
        public string Model { get; set; } = null!;
        public IReadOnlyList<OpenAiChatMessage> Messages { get; set; } = [];
        public OpenAiResponseFormat? ResponseFormat { get; set; }
        public float? Temperature { get; set; }
    }

    internal sealed class OpenAiResponseFormat
    {
        public string Type { get; set; } = null!;
    }

    internal sealed class OpenAiChatCompletionResponse
    {
        public List<OpenAiChatChoice>? Choices { get; set; }
        public OpenAiChatUsage? Usage { get; set; }
    }

    internal sealed class OpenAiChatChoice
    {
        public OpenAiChatResponseMessage? Message { get; set; }
    }

    internal sealed class OpenAiChatResponseMessage
    {
        public string? Content { get; set; }
    }

    internal sealed class OpenAiChatUsage
    {
        public int? PromptTokens { get; set; }
        public int? CompletionTokens { get; set; }
        public int? TotalTokens { get; set; }
    }
}
