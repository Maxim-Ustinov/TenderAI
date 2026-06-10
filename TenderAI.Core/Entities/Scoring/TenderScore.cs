namespace TenderAI.Core.Entities
{
    public class TenderScore
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }

        // Предварительный балл (состояние-1 DeepAnalysisJob): по документам, без
        // заказчика. Видим Free. Состояние-2 эти поля НЕ трогает.
        public int Profitability { get; set; }
        public int Competition { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }

        // Глубокий анализ (DeepAnalysisJob) — заполняется из скачанных документов.
        // Все поля nullable: null = глубокий анализ ещё не делали / невозможен.
        public int? OverallScore { get; set; }            // Metacritic-style итог 0-100; effective/compat-поле: джобы пишут сюда актуальный итог, API подменяет по тарифу
        // Двухступенчатый итог. Состояние-2 НЕ трогает TenderOnlyOverallScore,
        // состояние-1 НЕ трогает CustomerAwareOverallScore.
        public int? TenderOnlyOverallScore { get; set; }     // состояние-1: оценка только самого тендера, без заказчика. Видна Free и Pro
        public int? CustomerAwareOverallScore { get; set; }  // состояние-2: оценка с учётом статистики заказчика. Только Pro
        public string? ScoreBreakdown { get; set; }       // JSON-объект с детализацией Profitability/Competition
        public string? Summary { get; set; }
        public string? TechnicalRequirements { get; set; }  // JSON-массив строк
        public string? Risks { get; set; }                  // JSON-массив объектов [{category, severity, text}]
        public string? RequirementsForBidder { get; set; }  // JSON-массив [{requirement, isCritical}] — лицензии, опыт, СРО
        public string? Recommendation { get; set; }         // "participate" | "skip" | "review"
        public int? Confidence { get; set; }               // 0-100
        public DateTime? DeepAnalyzedAt { get; set; }
        // null | "pending" | "preliminary" | "done" | "failed" | "skipped" | "failed_budget" | "waiting_customer_stats"
        // "preliminary" = состояние-1 готово (сухой анализ по документам, без заказчика);
        // "done" = состояние-2 применено (учтён заказчик). См. CustomerContextAppliedAt.
        public string? DeepStatus { get; set; }
        // Когда к анализу был применён контекст заказчика (состояние-2). null =
        // оценка ещё без заказчика (preliminary). Маркер провенанса: позволяет
        // отличить «оценка с заказчиком» от «ещё без него» без догадок.
        public DateTime? CustomerContextAppliedAt { get; set; }
        public string? AttachmentsFingerprint { get; set; } // SHA-256 от хэшей файлов — для детекта изменений
        public int? TokensUsed { get; set; }
    }
}
