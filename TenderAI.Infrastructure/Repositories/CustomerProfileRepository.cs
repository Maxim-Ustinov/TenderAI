using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class CustomerProfileRepository : ICustomerProfileRepository
    {
        private readonly AppDbContext _db;

        public CustomerProfileRepository(AppDbContext db)
        {
            _db = db;
        }

        public Task<CustomerProfile?> GetByInnAsync(string inn)
        {
            return _db.CustomerProfiles
                .AsNoTracking()
                .Include(p => p.Stats)
                .FirstOrDefaultAsync(p => p.Inn == inn);
        }

        public Task<CustomerProfile?> GetByInnLightAsync(string inn)
        {
            return _db.CustomerProfiles
                .FirstOrDefaultAsync(p => p.Inn == inn);
        }

        public async Task AddAsync(CustomerProfile profile)
        {
            _db.CustomerProfiles.Add(profile);
            await _db.SaveChangesAsync();
        }

        public async Task UpdateAsync(CustomerProfile profile)
        {
            _db.CustomerProfiles.Update(profile);
            await _db.SaveChangesAsync();
        }

        public Task<List<string>> GetStaleActiveInnsAsync(int staleDays, int activityDays, int limit)
        {
            var staleThreshold = DateTime.UtcNow.AddDays(-staleDays);
            var activityThreshold = DateTime.UtcNow.AddDays(-activityDays);

            // Активный = есть тендер опубликованный за последние activityDays.
            // Tender.Customer.Inn — owned, ходит через Customer_Inn колонку.
            var activeInns = _db.Tenders
                .Where(t => t.PublishedAt != null && t.PublishedAt > activityThreshold
                            && t.Customer != null && t.Customer.Inn != null)
                .Select(t => t.Customer!.Inn!)
                .Distinct();

            return _db.CustomerProfiles
                .Where(p => (p.ContractsSyncedAt == null || p.ContractsSyncedAt < staleThreshold)
                            && activeInns.Contains(p.Inn))
                .OrderBy(p => p.ContractsSyncedAt ?? DateTime.MinValue)
                .Select(p => p.Inn)
                .Take(limit)
                .ToListAsync();
        }
    }
}
