using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class TenderRepository : ITenderRepository
    {
        private readonly AppDbContext _db;
        public TenderRepository(AppDbContext db)
        {
            _db = db;
        }

        public Tender? GetById(Guid id)
        {
            return _db.Tenders
                .AsNoTracking()
                .Include(t => t.TenderScore)
                .Include(t => t.Lots.OrderBy(l => l.LotNumber))
                    .ThenInclude(l => l.PurchaseObjects.OrderBy(o => o.PositionNumber))
                .Include(t => t.FinancialAssurance)
                .Include(t => t.Documents.OrderBy(d => d.Section).ThenBy(d => d.FileName))
                .FirstOrDefault(t => t.Id == id);
        }

        public IQueryable<Tender> Query()
        {
            return _db.Tenders
                .AsNoTracking()
                .Include(t => t.TenderScore)
                .Include(t => t.Lots.OrderBy(l => l.LotNumber))
                .Include(t => t.FinancialAssurance)
                .Include(t => t.Documents.OrderBy(d => d.Section).ThenBy(d => d.FileName));
        }

        // Лёгкий запрос для ленты: без 1:N-коллекций (Lots/FinancialAssurance/Documents).
        // Owned-сущности (Customer, TenderProcedure, ContractPrice, ...) приходят сами —
        // они в той же таблице Tenders (table splitting), Include для них не нужен.
        // TenderScore — отдельная таблица, оставляем: нужна карточке, фильтру «оценка» и сортировке.
        public IQueryable<Tender> QueryFeed()
        {
            return _db.Tenders
                .AsNoTracking()
                .Include(t => t.TenderScore);
        }
    }
}
