namespace TenderAI.Core.Entities
{
    // Учёт суточного расхода токенов GPT. Одна строка на дату.
    // Используется для budget guard в DeepAnalysisJob.
    public class DailyTokenUsage
    {
        public DateOnly Date { get; set; }       // PK
        public long TokensIn { get; set; }
        public long TokensOut { get; set; }
        public decimal EstimatedCostRub { get; set; }
        public int DeepAnalysisCount { get; set; }  // сколько глубоких анализов сделано за день
        public DateTime UpdatedAt { get; set; }
    }
}
