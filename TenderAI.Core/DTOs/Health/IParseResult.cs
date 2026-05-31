namespace TenderAI.Core.DTOs
{
    public interface IParseResult
    {
        bool Success { get; }
        string ParserName { get; }
        string SourceUrl { get; }
        ParseFailureCategory FailureCategory { get; }
        int? HttpStatusCode { get; }
        HashSet<string> FieldsExtracted { get; }
        HashSet<string> FieldsMissing { get; }
        List<ParseIssue> Issues { get; }
        string? RawHtmlSnapshotPath { get; }
    }
}
