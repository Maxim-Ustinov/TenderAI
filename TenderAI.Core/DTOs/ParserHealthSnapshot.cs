namespace TenderAI.Core.DTOs
{
    public class ParserHealthSnapshot
    {
        public string ParserName { get; set; } = "";
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public int AttemptsTotal { get; set; }
        public int SuccessTotal { get; set; }
        public int FailedTransport { get; set; }
        public int FailedStructural { get; set; }
        public int FailedSemantic { get; set; }
        public Dictionary<string, ParserFieldHealthStats> Fields { get; set; } = [];
        public List<ParserIssueHealthStats> Issues { get; set; } = [];
        public string? LastSnapshotPath { get; set; }
    }
}
