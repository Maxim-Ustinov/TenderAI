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
                .Include(t => t.TenderScore)
                .Include(t => t.Lots.OrderBy(l => l.LotNumber))
                .Include(t => t.FinancialAssurance)
                .FirstOrDefault(t => t.Id == id);
        }

        public IQueryable<Tender> Query()
        {
            return _db.Tenders
                .Include(t => t.TenderScore)
                .Include(t => t.Lots.OrderBy(l => l.LotNumber))
                .Include(t => t.FinancialAssurance);
        }
    }
}