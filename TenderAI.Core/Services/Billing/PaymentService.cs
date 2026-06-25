using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Options;

namespace TenderAI.Core.Services
{
    public class PaymentService
    {
        private readonly IPaymentRepository _payments;
        private readonly IUserRepository _users;
        private readonly IYookassaClient _yookassa;
        private readonly BillingOptions _billing;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(
            IPaymentRepository payments,
            IUserRepository users,
            IYookassaClient yookassa,
            IOptions<BillingOptions> billing,
            ILogger<PaymentService> logger)
        {
            _payments = payments;
            _users = users;
            _yookassa = yookassa;
            _billing = billing.Value;
            _logger = logger;
        }

        public async Task<CreateYookassaPaymentResponse> CreateProPaymentAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var user = await _users.GetByIdAsync(userId)
                ?? throw new InvalidOperationException("User not found");

            var now = DateTime.UtcNow;
            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Provider = "yookassa",
                ProductCode = _billing.ProProductCode,
                Amount = _billing.ProMonthlyPriceRub,
                Currency = _billing.Currency,
                Status = "pending",
                IdempotenceKey = Guid.NewGuid().ToString("N"),
                CreatedAt = now,
                UpdatedAt = now
            };

            await _payments.AddAsync(payment);

            try
            {
                var snapshot = await _yookassa.CreatePaymentAsync(
                    payment.Id,
                    userId,
                    user.Email,
                    payment.ProductCode,
                    payment.Amount,
                    payment.Currency,
                    payment.IdempotenceKey!,
                    cancellationToken);

                payment.YukassaPaymentId = snapshot.Id;
                payment.Status = NormalizeStatus(snapshot.Status);
                payment.ConfirmationUrl = snapshot.ConfirmationUrl;
                payment.UpdatedAt = DateTime.UtcNow;
                await _payments.UpdateAsync(payment);

                if (string.IsNullOrWhiteSpace(snapshot.ConfirmationUrl))
                    throw new InvalidOperationException("YooKassa did not return confirmation_url");

                return new CreateYookassaPaymentResponse
                {
                    PaymentId = payment.Id,
                    YookassaPaymentId = payment.YukassaPaymentId,
                    ConfirmationUrl = snapshot.ConfirmationUrl!,
                    Status = payment.Status,
                    Amount = payment.Amount,
                    Currency = payment.Currency
                };
            }
            catch
            {
                payment.Status = "create_failed";
                payment.UpdatedAt = DateTime.UtcNow;
                await _payments.UpdateAsync(payment);
                throw;
            }
        }

        public async Task<PaymentStatusResponse?> GetStatusAsync(Guid userId, Guid paymentId)
        {
            var payment = await _payments.GetByIdForUserAsync(paymentId, userId);
            if (payment == null) return null;

            var user = await _users.GetByIdAsync(userId);
            return new PaymentStatusResponse
            {
                PaymentId = payment.Id,
                Status = payment.Status,
                PaidAt = payment.PaidAt,
                IsPro = user?.IsPro == true
                    && (!user.ProExpiresAt.HasValue || user.ProExpiresAt.Value > DateTime.UtcNow),
                ProExpiresAt = user?.ProExpiresAt
            };
        }

        public async Task HandleYookassaWebhookAsync(
            string rawJson,
            CancellationToken cancellationToken = default)
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            var eventName = TryGetString(root, "event");
            if (eventName != "payment.succeeded" && eventName != "payment.canceled")
            {
                _logger.LogDebug("Ignored YooKassa webhook event {Event}", eventName);
                return;
            }

            if (!root.TryGetProperty("object", out var paymentObject))
                throw new InvalidOperationException("YooKassa webhook without object");

            var yookassaPaymentId = TryGetString(paymentObject, "id");
            if (string.IsNullOrWhiteSpace(yookassaPaymentId))
                throw new InvalidOperationException("YooKassa webhook without payment id");

            var payment = await _payments.GetByYookassaPaymentIdAsync(yookassaPaymentId);
            if (payment == null)
            {
                _logger.LogWarning(
                    "YooKassa webhook for unknown payment {YookassaPaymentId}",
                    yookassaPaymentId);
                return;
            }

            payment.RawWebhookJson = rawJson;
            payment.UpdatedAt = DateTime.UtcNow;

            var verified = await _yookassa.GetPaymentAsync(yookassaPaymentId, cancellationToken);
            var verifiedStatus = NormalizeStatus(verified.Status);

            if (eventName == "payment.canceled" || verifiedStatus == "canceled")
            {
                payment.Status = "canceled";
                await _payments.UpdateAsync(payment);
                return;
            }

            if (verifiedStatus != "succeeded")
            {
                payment.Status = verifiedStatus;
                await _payments.UpdateAsync(payment);
                return;
            }

            if (payment.Status == "succeeded")
            {
                await _payments.UpdateAsync(payment);
                return;
            }

            payment.Status = "succeeded";
            payment.PaidAt = DateTime.UtcNow;
            await _payments.UpdateAsync(payment);
            await ActivateProAsync(payment.UserId);
        }

        private async Task ActivateProAsync(Guid userId)
        {
            var user = await _users.GetByIdAsync(userId);
            if (user == null)
            {
                _logger.LogWarning("Cannot activate Pro: user {UserId} not found", userId);
                return;
            }

            var now = DateTime.UtcNow;
            var start = user.ProExpiresAt.HasValue && user.ProExpiresAt.Value > now
                ? user.ProExpiresAt.Value
                : now;

            user.IsPro = true;
            user.ProExpiresAt = start.AddMonths(Math.Max(1, _billing.ProMonths));
            _users.Update(user);
        }

        private static string NormalizeStatus(string? status)
        {
            return string.IsNullOrWhiteSpace(status)
                ? "unknown"
                : status.Trim().ToLowerInvariant();
        }

        private static string? TryGetString(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out var value)
                && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
    }
}
