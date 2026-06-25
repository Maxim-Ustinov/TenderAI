using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class PaymentRepository : IPaymentRepository
    {
        private readonly AppDbContext _db;

        public PaymentRepository(AppDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(Payment payment)
        {
            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();
        }

        public Task<Payment?> GetByIdForUserAsync(Guid paymentId, Guid userId)
        {
            return _db.Payments
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == paymentId && p.UserId == userId);
        }

        public Task<Payment?> GetByYookassaPaymentIdAsync(string yookassaPaymentId)
        {
            return _db.Payments
                .FirstOrDefaultAsync(p => p.YukassaPaymentId == yookassaPaymentId);
        }

        public async Task UpdateAsync(Payment payment)
        {
            _db.Payments.Update(payment);
            await _db.SaveChangesAsync();
        }
    }
}
