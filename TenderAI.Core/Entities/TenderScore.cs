namespace TenderAI.Core.Entities
{
    public class TenderScore
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }

        // Быстрый анализ (ScoringJob) — заполняется из RSS+HTML метаданных
        public int Profitability { get; set; }
        public int Competition { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }

        // Глубокий анализ (DeepAnalysisJob) — заполняется из скачанных документов.
        // Все поля nullable: null = глубокий анализ ещё не делали / невозможен.
        public int? OverallScore { get; set; }            // Metacritic-style итог 0-100
        public string? ScoreBreakdown { get; set; }       // JSON-объект с детализацией Profitability/Competition
        public string? Summary { get; set; }
        public string? TechnicalRequirements { get; set; }  // JSON-массив строк
        public string? Risks { get; set; }                  // JSON-массив объектов [{category, severity, text}]
        public string? RequirementsForBidder { get; set; }  // JSON-массив [{requirement, isCritical}] — лицензии, опыт, СРО
        public string? Recommendation { get; set; }         // "participate" | "skip" | "review"
        public int? Confidence { get; set; }               // 0-100
        public DateTime? DeepAnalyzedAt { get; set; }
        public string? DeepStatus { get; set; }            // null | "pending" | "done" | "failed" | "skipped"
        public string? AttachmentsFingerprint { get; set; } // SHA-256 от хэшей файлов — для детекта изменений
        public int? TokensUsed { get; set; }
    }
}
