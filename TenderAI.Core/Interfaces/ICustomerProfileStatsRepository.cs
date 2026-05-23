using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ICustomerProfileStatsRepository
    {
        Task<CustomerProfileStats?> GetAsync(Guid customerProfileId);

        // Upsert только числовых агрегатов и JSON-топов. AI-поля сохраняются,
        // чтобы пересчёт статистики не стирал готовое описание заказчика.
        Task UpsertAggregatesAsync(CustomerProfileStats stats);

        // Обновление только AI-полей после CustomerAiSummaryService.
        Task UpdateAiSummaryAsync(
            Guid customerProfileId,
            string? aiSummary,
            int? reliabilityScore,
            string? redFlagsJson,
            DateTime generatedAt,
            int basedOnContractCount,
            int tokensUsed);
    }
}
