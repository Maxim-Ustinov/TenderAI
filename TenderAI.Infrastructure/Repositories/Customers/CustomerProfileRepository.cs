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

        // Точечный апдейт identity-полей: пишет SQL UPDATE только по перечисленным
        // колонкам (ExecuteUpdate минует change-tracker), НЕ трогая Contracts*Sync* —
        // поэтому параллельный CustomerContractsParseJob не теряет свои отметки.
        public Task UpdateProfileFieldsAsync(CustomerProfile p)
        {
            return _db.CustomerProfiles
                .Where(x => x.Id == p.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Kpp, p.Kpp)
                    .SetProperty(x => x.Ogrn, p.Ogrn)
                    .SetProperty(x => x.Name, p.Name)
                    .SetProperty(x => x.ShortName, p.ShortName)
                    .SetProperty(x => x.Address, p.Address)
                    .SetProperty(x => x.RegisteredAt, p.RegisteredAt)
                    .SetProperty(x => x.OkvedsJson, p.OkvedsJson)
                    .SetProperty(x => x.OkpoCode, p.OkpoCode)
                    .SetProperty(x => x.OkatoCode, p.OkatoCode)
                    .SetProperty(x => x.OktmoCode, p.OktmoCode)
                    .SetProperty(x => x.ContactEmail, p.ContactEmail)
                    .SetProperty(x => x.ContactPhone, p.ContactPhone)
                    .SetProperty(x => x.IcoCodesJson, p.IcoCodesJson)
                    .SetProperty(x => x.ProfileSyncedAt, p.ProfileSyncedAt)
                    .SetProperty(x => x.SyncStatus, p.SyncStatus));
        }

        // Точечный апдейт sync-полей одного закона + общий ContractsSyncedAt.
        // НЕ трогает identity-поля → параллельный UpsertCustomerJob их не теряет.
        public Task UpdateContractsSyncAsync(
            string inn, int lawType, DateTime lawSyncedAt, string lawStatus, DateTime? contractsSyncedAt)
        {
            if (lawType == 44)
            {
                return _db.CustomerProfiles
                    .Where(p => p.Inn == inn)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Contracts44SyncedAt, lawSyncedAt)
                        .SetProperty(p => p.Contracts44SyncStatus, lawStatus)
                        .SetProperty(p => p.ContractsSyncedAt, contractsSyncedAt));
            }

            return _db.CustomerProfiles
                .Where(p => p.Inn == inn)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Contracts223SyncedAt, lawSyncedAt)
                    .SetProperty(p => p.Contracts223SyncStatus, lawStatus)
                    .SetProperty(p => p.ContractsSyncedAt, contractsSyncedAt));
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
                .Where(p => (p.Contracts44SyncedAt == null
                            || p.Contracts223SyncedAt == null
                            || p.ContractsSyncedAt == null
                            || p.ContractsSyncedAt < staleThreshold)
                            && activeInns.Contains(p.Inn))
                .OrderBy(p => p.ContractsSyncedAt ?? DateTime.MinValue)
                .Select(p => p.Inn)
                .Take(limit)
                .ToListAsync();
        }

        public Task<List<string>> GetStaleProfileInnsAsync(int staleDays, int activityDays, int limit)
        {
            var staleThreshold = DateTime.UtcNow.AddDays(-staleDays);
            var activityThreshold = DateTime.UtcNow.AddDays(-activityDays);

            // Активный = есть тендер за последние activityDays (тот же критерий,
            // что у контракт-рефреша) — не тратим запросы на заказчиков, которых
            // уже не показываем. ProfileSyncedAt не nullable, так что без null-веток.
            var activeInns = _db.Tenders
                .Where(t => t.PublishedAt != null && t.PublishedAt > activityThreshold
                            && t.Customer != null && t.Customer.Inn != null)
                .Select(t => t.Customer!.Inn!)
                .Distinct();

            return _db.CustomerProfiles
                .Where(p => p.ProfileSyncedAt < staleThreshold && activeInns.Contains(p.Inn))
                .OrderBy(p => p.ProfileSyncedAt)
                .Select(p => p.Inn)
                .Take(limit)
                .ToListAsync();
        }
    }
}
