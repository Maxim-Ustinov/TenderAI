namespace TenderAI.Core.DTOs
{
    public class CustomerAiSummaryResult
    {
        public string? Summary { get; set; }
        public int ReliabilityScore { get; set; }
        public List<string> RedFlags { get; set; } = [];

        public int? TokensIn { get; set; }
        public int? TokensOut { get; set; }
        public int? TokensUsed { get; set; }
    }
}
