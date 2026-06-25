using TenderAI.Core.DTOs;

namespace TenderAI.Core.Interfaces
{
    public interface IYookassaClient
    {
        Task<YookassaPaymentSnapshot> CreatePaymentAsync(
            Guid paymentId,
            Guid userId,
            string userEmail,
            string productCode,
            decimal amount,
            string currency,
            string idempotenceKey,
            CancellationToken cancellationToken = default);

        Task<YookassaPaymentSnapshot> GetPaymentAsync(
            string yookassaPaymentId,
            CancellationToken cancellationToken = default);
    }
}
