namespace TenderAI.Core.DTOs
{
    // Полный результат глубокого анализа тендера от GPT.
    public class DeepAnalysisDTO
    {
        public string? Summary { get; set; }
        public string? Description { get; set; }      // короткое сухое «почему» для карточки (Free); без заказчика
        public int? OverallScore { get; set; }       // Metacritic-итог 0-100
        public string? Recommendation { get; set; }  // "participate" | "skip" | "review"
        public int? Confidence { get; set; }         // уверенность модели 0-100
        public ScoreBreakdownDTO? Scores { get; set; }
        public List<string>? TechnicalRequirements { get; set; }
        public List<RiskItemDTO>? Risks { get; set; }
        public List<BidderRequirementDTO>? RequirementsForBidder { get; set; }
        public int? TokensIn { get; set; }
        public int? TokensOut { get; set; }
        public int? TokensUsed { get; set; }
    }

    public class ScoreBreakdownDTO
    {
        public ScoreDetailDTO? Profitability { get; set; }
        public ScoreDetailDTO? Competition { get; set; }
    }

    public class ScoreDetailDTO
    {
        public int Total { get; set; }
        public Dictionary<string, ComponentScoreDTO>? Components { get; set; }
    }

    public class ComponentScoreDTO
    {
        public int Score { get; set; }
        public string? Reasoning { get; set; }
    }

    public class RiskItemDTO
    {
        public string Category { get; set; } = string.Empty;  // legal | commercial | deadlines | documentation | technical
        public string Severity { get; set; } = string.Empty;  // high | medium | low
        public string Text { get; set; } = string.Empty;
    }

    public class BidderRequirementDTO
    {
        public string Requirement { get; set; } = string.Empty;
        public bool IsCritical { get; set; }
    }
}
