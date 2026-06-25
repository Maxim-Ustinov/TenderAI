using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Options;

namespace TenderAI.Infrastructure.ExternalServices.Yookassa
{
    public class YookassaClient : IYookassaClient
    {
        private readonly HttpClient _http;
        private readonly YookassaOptions _options;

        public YookassaClient(HttpClient http, IOptions<YookassaOptions> options)
        {
            _http = http;
            _options = options.Value;
            _http.BaseAddress = new Uri(NormalizeBaseUrl(_options.ApiBaseUrl));
            _http.Timeout = TimeSpan.FromSeconds(30);
        }

        public async Task<YookassaPaymentSnapshot> CreatePaymentAsync(
            Guid paymentId,
            Guid userId,
            string userEmail,
            string productCode,
            decimal amount,
            string currency,
            string idempotenceKey,
            CancellationToken cancellationToken = default)
        {
            EnsureConfigured();

            var payload = new Dictionary<string, object?>
            {
                ["amount"] = new Dictionary<string, string>
                {
                    ["value"] = amount.ToString("0.00", CultureInfo.InvariantCulture),
                    ["currency"] = currency
                },
                ["capture"] = true,
                ["confirmation"] = new Dictionary<string, string>
                {
                    ["type"] = "redirect",
                    ["return_url"] = _options.ReturnUrl
                },
                ["description"] = "TenderScope PRO на 1 месяц",
                ["metadata"] = new Dictionary<string, string>
                {
                    ["paymentId"] = paymentId.ToString(),
                    ["userId"] = userId.ToString(),
                    ["productCode"] = productCode
                }
            };

            if (_options.SendReceipt)
                payload["receipt"] = BuildReceipt(
                    userEmail,
                    amount,
                    currency,
                    _options.VatCode);

            using var request = CreateRequest(HttpMethod.Post, "payments", idempotenceKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    $"YooKassa create payment failed: {(int)response.StatusCode} {body}");

            return ParsePayment(body);
        }

        public async Task<YookassaPaymentSnapshot> GetPaymentAsync(
            string yookassaPaymentId,
            CancellationToken cancellationToken = default)
        {
            EnsureConfigured();

            using var request = CreateRequest(
                HttpMethod.Get,
                $"payments/{Uri.EscapeDataString(yookassaPaymentId)}",
                idempotenceKey: null);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    $"YooKassa get payment failed: {(int)response.StatusCode} {body}");

            return ParsePayment(body);
        }

        private HttpRequestMessage CreateRequest(
            HttpMethod method,
            string path,
            string? idempotenceKey)
        {
            var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes(
                    $"{Normalize(_options.ShopId)}:{Normalize(_options.SecretKey)}")));

            if (!string.IsNullOrWhiteSpace(idempotenceKey))
                request.Headers.TryAddWithoutValidation("Idempotence-Key", idempotenceKey);

            return request;
        }

        private static Dictionary<string, object?> BuildReceipt(
            string userEmail,
            decimal amount,
            string currency,
            int vatCode)
        {
            return new Dictionary<string, object?>
            {
                ["customer"] = new Dictionary<string, string>
                {
                    ["email"] = userEmail
                },
                ["items"] = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["description"] = "TenderScope PRO на 1 месяц",
                        ["quantity"] = "1.00",
                        ["amount"] = new Dictionary<string, string>
                        {
                            ["value"] = amount.ToString("0.00", CultureInfo.InvariantCulture),
                            ["currency"] = currency
                        },
                        ["vat_code"] = vatCode,
                        ["payment_subject"] = "service",
                        ["payment_mode"] = "full_payment"
                    }
                }
            };
        }

        private static YookassaPaymentSnapshot ParsePayment(string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            return new YookassaPaymentSnapshot
            {
                Id = GetString(root, "id") ?? "",
                Status = GetString(root, "status") ?? "unknown",
                Paid = root.TryGetProperty("paid", out var paid)
                    && paid.ValueKind == JsonValueKind.True,
                ConfirmationUrl = root.TryGetProperty("confirmation", out var confirmation)
                    ? GetString(confirmation, "confirmation_url")
                    : null
            };
        }

        private void EnsureConfigured()
        {
            if (string.IsNullOrWhiteSpace(Normalize(_options.ShopId))
                || string.IsNullOrWhiteSpace(Normalize(_options.SecretKey))
                || Normalize(_options.ShopId) == "SET_IN_USER_SECRETS"
                || Normalize(_options.SecretKey) == "SET_IN_USER_SECRETS")
            {
                throw new InvalidOperationException("YooKassa credentials are not configured");
            }
        }

        private static string? GetString(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        private static string NormalizeBaseUrl(string? value)
        {
            var url = string.IsNullOrWhiteSpace(value)
                ? "https://api.yookassa.ru/v3/"
                : value.Trim();

            return url.EndsWith('/') ? url : url + "/";
        }

        private static string Normalize(string? value)
        {
            return (value ?? "")
                .Trim()
                .Replace("\r", "")
                .Replace("\n", "")
                .Replace("\0", "");
        }
    }
}
