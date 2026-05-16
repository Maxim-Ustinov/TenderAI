namespace TenderAI.Core.Interfaces
{
    public interface ITokenUsageTracker
    {
        /// <summary>
        /// Проверяет, превышен ли дневной бюджет на токены GPT.
        /// Возвращает (exceeded, currentCostRub, budgetRub).
        /// </summary>
        Task<BudgetStatus> CheckBudgetAsync(CancellationToken ct = default);

        /// <summary>
        /// Атомарно инкрементирует счётчик токенов за текущую дату (UTC).
        /// Используется PostgreSQL UPSERT, безопасно для параллельных вызовов.
        /// </summary>
        Task RecordUsageAsync(int tokensIn, int tokensOut, CancellationToken ct = default);
    }

    public record BudgetStatus(bool Exceeded, decimal CurrentCostRub, decimal BudgetRub);
}
