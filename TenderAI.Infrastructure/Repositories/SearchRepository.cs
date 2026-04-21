using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class SearchRepository : ISearchRepository
    {
        private readonly AppDbContext _db;
        public SearchRepository(AppDbContext db)
        {
            _db = db;
        }
        public void Add(SearchProfile searchProfile)
        {
            _db.SearchProfiles.Add(searchProfile);
            _db.SaveChanges();
        }
        public List<SearchProfile> GetByUserId(Guid userId)
        {
            return _db.SearchProfiles.Where(sp => sp.UserId == userId).ToList();
        }

        public void Delete(Guid id, Guid userId)
        {
            _db.SearchProfiles.Where(sp => sp.Id == id && sp.UserId == userId).ExecuteDelete();
        }

        public SearchProfile Update(SearchProfile profile)
        {
            _db.SearchProfiles.Update(profile);
            _db.SaveChanges();
            return profile;
        }

        public SearchProfile? GetByIdForUser(Guid id, Guid userId)
        {
            return _db.SearchProfiles.FirstOrDefault(sp => sp.Id == id && sp.UserId == userId);
        }
    }
}