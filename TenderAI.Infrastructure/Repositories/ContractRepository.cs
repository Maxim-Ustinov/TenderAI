using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
    public class ContractRepository : IContractRepository
    {
        private readonly AppDbContext _db;

        public ContractRepository(AppDbContext db)
        {
            _db = db;
        }

        public Task<Contract?> GetByRegistryNumberAsync(int lawType, string registryNumber)
        {
            return _db.Contracts
                .FirstOrDefaultAsync(c => c.LawType == lawType && c.RegistryNumber == registryNumber);
        }

        public async Task<HashSet<string>> GetExistingRegistryNumbersAsync(int lawType, IEnumerable<string> registryNumbers)
        {
            var list = registryNumbers.ToList();
            if (list.Count == 0) return new HashSet<string>();

            var found = await _db.Contracts
                .Where(c => c.LawType == lawType && list.Contains(c.RegistryNumber))
                .Select(c => c.RegistryNumber)
                .ToListAsync();
            return new HashSet<string>(found);
        }

        public Task<List<Contract>> GetByRegistryNumbersAsync(int lawType, IEnumerable<string> registryNumbers)
        {
            var list = registryNumbers.ToList();
            if (list.Count == 0) return Task.FromResult(new List<Contract>());

            return _db.Contracts
                .Where(c => c.LawType == lawType && list.Contains(c.RegistryNumber))
                .ToListAsync();
        }

        public async Task AddRangeAsync(IEnumerable<Contract> contracts)
        {
            _db.Contracts.AddRange(contracts);
            await _db.SaveChangesAsync();
        }

        public async Task UpdateRangeAsync(IEnumerable<Contract> contracts)
        {
            _db.Contracts.UpdateRange(contracts);
            await _db.SaveChangesAsync();
        }

        public IQueryable<Contract> QueryByCustomerInn(string customerInn)
        {
            return _db.Contracts
                .AsNoTracking()
                .Where(c => c.CustomerInn == customerInn);
        }

        public Task<List<Contract>> GetActiveContractsForRefreshAsync(int olderThanDays, int limit)
        {
            var threshold = DateTime.UtcNow.AddDays(-olderThanDays);
            return _db.Contracts
                .Where(c => c.LastSyncedAt < threshold
                            && (c.Stage == "Исполнение" || c.Stage == "Заключение"))
                .OrderBy(c => c.LastSyncedAt)
                .Take(limit)
                .ToListAsync();
        }
    }
}
