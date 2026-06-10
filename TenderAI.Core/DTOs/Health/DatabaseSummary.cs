namespace TenderAI.Core.DTOs
{
    public class DatabaseSummary
    {
        public int TotalTenders { get; set; }
        public Dictionary<string, int> ByLawType { get; set; } = new();
        public Dictionary<string, int> ByStage { get; set; } = new();
        public Dictionary<string, int> TopRegions { get; set; } = new();
        public decimal? PriceMin { get; set; }
        public decimal? PriceMax { get; set; }
        public decimal? PriceMedian { get; set; }
        public Dictionary<string, int> ProfitabilityBuckets { get; set; } = new();
        public Dictionary<string, int> CompetitionBuckets { get; set; } = new();
        public Dictionary<string, int> ScoreReadiness { get; set; } = new();
        public List<string> TopKeywords { get; set; } = new();
        public DateTime GeneratedAt { get; set; }
    }
}
