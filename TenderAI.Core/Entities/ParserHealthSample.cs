namespace TenderAI.Core.Entities
{
    public class ParserHealthSample
    {
        public Guid Id { get; set; }
        public string ParserName { get; set; } = null!;
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public int AttemptsTotal { get; set; }
        public int SuccessTotal { get; set; }
        public int FailedTransport { get; set; }
        public int FailedStructural { get; set; }
        public int FailedSemantic { get; set; }
        public string? FieldsExtractionStatsJson { get; set; }
        public string? IssuesJson { get; set; }
        public string? LastSnapshotPath { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
