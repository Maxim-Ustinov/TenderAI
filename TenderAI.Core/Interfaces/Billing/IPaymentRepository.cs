using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IPaymentRepository
    {
        Task AddAsync(Payment payment);
        Task<Payment?> GetByIdForUserAsync(Guid paymentId, Guid userId);
        Task<Payment?> GetByYookassaPaymentIdAsync(string yookassaPaymentId);
        Task UpdateAsync(Payment payment);
    }
}
