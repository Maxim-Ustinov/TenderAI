using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    // Готовит TenderScore к отдаче клиенту: подменяет effective OverallScore и
    // DeepStatus по тарифу, для Free срезает PRO-контент.
    // Вызывать ТОЛЬКО на detached/AsNoTracking-сущностях: presenter мутирует поля,
    // на трекаемой сущности подмена уехала бы в БД при ближайшем SaveChanges.
    public static class TenderScorePresenter
    {
        public static void Apply(TenderScore? score, bool hasActivePro)
        {
            if (score == null) return;
            if (hasActivePro) ApplyProVisibility(score);
            else ApplyFreeVisibility(score);
        }

        // Free: всегда состояние-1 (TenderOnlyOverallScore) и всегда preliminary-
        // warning — даже если customer-aware итог уже готов в БД. PRO-контент срезаем.
        private static void ApplyFreeVisibility(TenderScore score)
        {
            var tenderOnly = score.TenderOnlyOverallScore ?? score.OverallScore;
            score.OverallScore = tenderOnly;
            score.CustomerAwareOverallScore = null;
            score.DeepStatus = tenderOnly.HasValue ? "preliminary" : null;

            score.ScoreBreakdown = null;
            score.Summary = null;
            score.TechnicalRequirements = null;
            score.Risks = null;
            score.RequirementsForBidder = null;
            score.Recommendation = null;
            score.Confidence = null;
            score.DeepAnalyzedAt = null;
            score.CustomerContextAppliedAt = null;
            score.AttachmentsFingerprint = null;
            score.TokensUsed = null;
        }

        // Pro: customer-aware итог только если есть и сам балл, и marker провенанса
        // CustomerContextAppliedAt. Иначе отдаём базовый state-1 и срезаем stale
        // customer-aware поле из ответа, чтобы клиент не принял его за полный анализ.
        private static void ApplyProVisibility(TenderScore score)
        {
            var legacyOverall = score.OverallScore;
            var tenderOnly = score.TenderOnlyOverallScore ?? legacyOverall;
            var customerAware = score.CustomerAwareOverallScore;
            var hasCustomerAware = customerAware.HasValue && score.CustomerContextAppliedAt.HasValue;

            score.OverallScore = hasCustomerAware ? customerAware : tenderOnly;
            if (!hasCustomerAware)
                score.CustomerAwareOverallScore = null;
            score.DeepStatus = hasCustomerAware ? "done"
                : tenderOnly.HasValue ? "preliminary"
                : null;
        }
    }
}
