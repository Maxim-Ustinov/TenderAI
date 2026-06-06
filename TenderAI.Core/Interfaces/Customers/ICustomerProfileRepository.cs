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

        // Точечные апдейты вместо full-entity Update: каждый job пишет ТОЛЬКО свои
        // колонки, поэтому параллельные UpsertCustomerJob и CustomerContractsParseJob
        // (у них разные Hangfire-локи → могут идти одновременно по одному ИНН) не
        // затирают изменения друг друга (lost update).
        //
        // Identity-поля профиля (имя/адрес/ОКВЭД/контакты/статус) — пишет UpsertCustomerJob.
        Task UpdateProfileFieldsAsync(CustomerProfile profile);
        // Sync-поля контрактов одного закона + общий ContractsSyncedAt — пишет CustomerContractsParseJob.
        Task UpdateContractsSyncAsync(string inn, int lawType, DateTime lawSyncedAt, string lawStatus, DateTime? contractsSyncedAt);

        // Список ИНН заказчиков, чья история контрактов устарела
        // (44/223 ещё не синхронизированы, ContractsSyncedAt == null
        // или < now - days) — для
        // CustomerContractsRefreshJob. Только активные: те, по которым мы
        // видели новые тендеры за последние 30 дней.
        Task<List<string>> GetStaleActiveInnsAsync(int staleDays, int activityDays, int limit);

        // Список ИНН активных заказчиков, чья карточка организации устарела
        // (ProfileSyncedAt < now - staleDays) — для CustomerProfileRefreshJob.
        // Активность определяется так же, как у контракт-рефреша: есть тендер
        // за последние activityDays.
        Task<List<string>> GetStaleProfileInnsAsync(int staleDays, int activityDays, int limit);
    }
}
