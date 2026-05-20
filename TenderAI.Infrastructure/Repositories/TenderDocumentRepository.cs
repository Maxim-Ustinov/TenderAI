using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class TenderDocumentRepository : ITenderDocumentRepository
    {
        private readonly AppDbContext _db;

        public TenderDocumentRepository(AppDbContext db)
        {
            _db = db;
        }

        public async Task ReplaceForTenderAsync(Guid tenderId, IEnumerable<TenderDocument> documents)
        {
            // Транзакционно: удалить старые → вставить новые. Безопасно при повторном парсинге.
            await using var tx = await _db.Database.BeginTransactionAsync();
            await _db.TenderDocuments
                .Where(d => d.TenderId == tenderId)
                .ExecuteDeleteAsync();

            var list = documents.ToList();
            if (list.Count > 0)
            {
                foreach (var d in list) d.TenderId = tenderId;
                _db.TenderDocuments.AddRange(list);
                await _db.SaveChangesAsync();
            }
            await tx.CommitAsync();
        }

        public Task<bool> HasAnyAsync(Guid tenderId) =>
            _db.TenderDocuments.AnyAsync(d => d.TenderId == tenderId);
    }
}
