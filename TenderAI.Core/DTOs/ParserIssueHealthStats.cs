namespace TenderAI.Core.DTOs
{
    public class ParserIssueHealthStats
    {
        public string? Field { get; set; }
        public ParseIssueSeverity Severity { get; set; }
        public string Message { get; set; } = "";
        public int Count { get; set; }
        public string? SelectorXPath { get; set; }
        public string? LastRawValue { get; set; }
    }
}
