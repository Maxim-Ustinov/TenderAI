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
        public List<Tender> GetAll()
        {
            return _db.Tenders.Include(t => t.TenderScore).ToList();
        }

        public Tender? GetById(Guid id)
        {
            return _db.Tenders.Include(t => t.TenderScore).FirstOrDefault( t=> t.Id == id);
        }
    }
}