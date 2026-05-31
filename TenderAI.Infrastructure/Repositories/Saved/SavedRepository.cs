using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace TenderAI.Infrastructure.Repositories
{
    public class SavedRepository : ISavedRepository
    {
        private readonly AppDbContext _db;
        
        public SavedRepository(AppDbContext db)
        {
            _db = db;
        }

        public void AddTender(SavedTender savedTender)
        {
            _db.SavedTenders.Add(savedTender);
            _db.SaveChanges();
        }

        public void Delete(Guid userId, Guid tenderId)
        {
            _db.SavedTenders.Where(st => st.TenderId == tenderId && st.UserId == userId).ExecuteDelete(); 
        }

        public List<SavedTender> GetByUserId(Guid userId)
        {
            return _db.SavedTenders
            .Where(st => st.UserId == userId)
            .Include(st => st.Tender)
            .ToList();
        }

        public bool Exists(Guid userId, Guid tenderId)
        {
            return _db.SavedTenders.Any(st => st.UserId == userId && st.TenderId == tenderId);
        }
    }
}