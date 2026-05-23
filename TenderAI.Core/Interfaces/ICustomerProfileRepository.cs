using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ICustomerProfileRepository
    {
        // Lookup по ИНН — основной путь использования. Возвращает профиль
        // вместе со Stats (через Include), чтобы избежать N+1 в DeepAnalysis.
        Task<CustomerProfile?> GetByInnAsync(string inn);

        // Минимальный fetch без Stats — для UpsertCustomerJob, ему Stats не нужны.
        Task<CustomerProfile?> GetByInnLightAsync(string inn);

        Task AddAsync(CustomerProfile profile);
        Task UpdateAsync(CustomerProfile profile);

        // Список ИНН заказчиков, чья история контрактов устарела
        // (ContractsSyncedAt == null или < now - days) — для
        // CustomerContractsRefreshJob. Только активные: те, по которым мы
        // видели новые тендеры за последние 30 дней.
        Task<List<string>> GetStaleActiveInnsAsync(int staleDays, int activityDays, int limit);
    }
}
