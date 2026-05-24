using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IContractRepository
    {
        // Lookup по закону + реестровому номеру — для дедупа при парсинге.
        // 44-ФЗ и 223-ФЗ живут в разных реестрах, поэтому одного номера мало.
        Task<Contract?> GetByRegistryNumberAsync(int lawType, string registryNumber);

        // Существующие RegistryNumber внутри конкретного закона — массовая
        // проверка дедупа для CustomerContractsParseJob (за один SQL вместо N).
        Task<HashSet<string>> GetExistingRegistryNumbersAsync(int lawType, IEnumerable<string> registryNumbers);

        // Полные существующие строки для upsert из реестра контрактов:
        // список даёт свежие Stage / FinalPrice / ExecutionEndAt.
        Task<List<Contract>> GetByRegistryNumbersAsync(int lawType, IEnumerable<string> registryNumbers);

        Task AddRangeAsync(IEnumerable<Contract> contracts);

        // Обновление существующих контрактов — для CustomerContractsRefreshJob:
        // Stage / FinalPrice / IsTerminated могут меняться по допсоглашениям
        // и расторжениям.
        Task UpdateRangeAsync(IEnumerable<Contract> contracts);

        // Все контракты заказчика. IQueryable, чтобы CustomerStatsCalculator
        // мог пушить агрегаты в SQL без материализации.
        IQueryable<Contract> QueryByCustomerInn(string customerInn);

        // Активные контракты которые давно не пере-проверяли — для
        // CustomerContractsRefreshJob. Активный = Stage IN ("Заключение",
        // "Исполнение"). Завершённые и расторгнутые перестали меняться.
        Task<List<Contract>> GetActiveContractsForRefreshAsync(int olderThanDays, int limit);
    }
}
