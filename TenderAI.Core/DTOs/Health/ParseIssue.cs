namespace TenderAI.Core.DTOs
{
    public class ParseIssue
    {
        public string? Field { get; set; }
        public ParseIssueSeverity Severity { get; set; } = ParseIssueSeverity.Warning;
        public string Message { get; set; } = "";
        public string? SelectorXPath { get; set; }
        public string? RawValue { get; set; }
    }
}
