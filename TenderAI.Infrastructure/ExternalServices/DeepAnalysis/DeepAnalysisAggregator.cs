using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices
{
    // Считает агрегатные scores (total, overallScore, recommendation)
    // из компонентов которые вернул GPT. Детерминированно, без участия модели.
    public static class DeepAnalysisAggregator
    {
        public static void ApplyCustomerStats(DeepAnalysisDTO dto, CustomerProfileStats? stats)
        {
            if (stats == null)
                return;

            if (dto.Scores?.Profitability?.Components == null)
                return;

            int reliabilityScore;
            string reasoning;
            if (stats.ReliabilityScore is int score)
            {
                reliabilityScore = score;
                reasoning = "Заменено точной историей заказчика: "
                    + $"{stats.TotalContracts} контрактов, "
                    + $"расторгнутых {stats.TerminatedContractsPercent:0.##}%, "
                    + $"уникальных поставщиков {stats.UniqueSuppliersCount}.";
            }
            else if (stats.TotalContracts == 0)
            {
                reliabilityScore = 50;
                reasoning = "История контрактов по этому заказчику не найдена. "
                    + "Это неизвестность, а не негативный сигнал, поэтому компонент оставлен нейтральным.";
            }
            else
            {
                return;
            }

            dto.Scores.Profitability.Components["customerReliability"] = new ComponentScoreDTO
            {
                Score = Math.Clamp(reliabilityScore, 0, 100),
                Reasoning = reasoning
            };
        }

        public static void FillAggregates(DeepAnalysisDTO dto)
        {
            if (dto.Scores == null) return;

            // 1) Total для Profitability и Competition (взвешенные средние компонентов)
            if (dto.Scores.Profitability?.Components is { Count: > 0 } pComp)
            {
                dto.Scores.Profitability.Total = RoundClamp(
                    Get(pComp, "marginPotential") * 0.45
                    + Get(pComp, "customerReliability") * 0.30
                    + Get(pComp, "executionSimplicity") * 0.25);
            }
            if (dto.Scores.Competition?.Components is { Count: > 0 } cComp)
            {
                dto.Scores.Competition.Total = RoundClamp(
                    Get(cComp, "expectedBidders") * 0.45
                    + Get(cComp, "requirementsStrictness") * 0.30
                    + Get(cComp, "regionalAvailability") * 0.25);
            }

            // 2) OverallScore — агрегат с учётом рисков
            var prof = dto.Scores.Profitability?.Total ?? 0;
            var comp = dto.Scores.Competition?.Total ?? 0;
            var strict = dto.Scores.Competition?.Components is { } cc
                ? Get(cc, "requirementsStrictness")
                : 0;
            var conf = dto.Confidence ?? 50;

            // base = Profitability * 0.55
            //      + (100 - Competition + RequirementsStrictness * 0.5) * 0.30
            //      + Confidence * 0.15
            var baseScore =
                prof * 0.55
                + (100 - comp + strict * 0.5) * 0.30
                + conf * 0.15;

            // Штрафы за риски
            int penalty = 0;
            int mediumPenalty = 0;
            if (dto.Risks != null)
            {
                foreach (var r in dto.Risks)
                {
                    if (r.Severity == "high")
                    {
                        penalty += r.Category switch
                        {
                            "legal" => 15,
                            "commercial" => 12,
                            "deadlines" => 8,
                            "technical" => 8,
                            "documentation" => 5,
                            _ => 5
                        };
                    }
                    else if (r.Severity == "medium")
                    {
                        mediumPenalty += 3;
                    }
                }
                if (mediumPenalty > 10) mediumPenalty = 10;
            }

            var overall = RoundClamp(baseScore - penalty - mediumPenalty);
            dto.OverallScore = overall;

            // 3) Recommendation выводится из OverallScore
            dto.Recommendation = overall >= 70 ? "participate"
                                : overall <= 35 ? "skip"
                                : "review";
        }

        private static int Get(IReadOnlyDictionary<string, ComponentScoreDTO> dict, string key)
            => dict.TryGetValue(key, out var v) ? v.Score : 0;

        private static int RoundClamp(double value)
        {
            var r = (int)Math.Round(value);
            if (r < 0) return 0;
            if (r > 100) return 100;
            return r;
        }
    }
}
