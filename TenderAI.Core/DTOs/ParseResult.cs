namespace TenderAI.Core.DTOs
{
    public class ParseResult<T> : IParseResult
    {
        public bool Success { get; set; }
        public T? Item { get; set; }
        public string ParserName { get; set; } = "";
        public string SourceUrl { get; set; } = "";
        public ParseFailureCategory FailureCategory { get; set; } = ParseFailureCategory.None;
        public int? HttpStatusCode { get; set; }
        public HashSet<string> FieldsExtracted { get; set; } = [];
        public HashSet<string> FieldsMissing { get; set; } = [];
        public List<ParseIssue> Issues { get; set; } = [];
        public string? RawHtmlSnapshotPath { get; set; }

        public ParseResult<T> MarkField(string field, bool extracted)
        {
            if (extracted)
            {
                FieldsMissing.Remove(field);
                FieldsExtracted.Add(field);
            }
            else if (!FieldsExtracted.Contains(field))
            {
                FieldsMissing.Add(field);
            }
            return this;
        }

        public ParseResult<T> AddIssue(
            string message,
            string? field = null,
            ParseIssueSeverity severity = ParseIssueSeverity.Warning,
            string? selectorXPath = null,
            string? rawValue = null)
        {
            Issues.Add(new ParseIssue
            {
                Field = field,
                Severity = severity,
                Message = message,
                SelectorXPath = selectorXPath,
                RawValue = rawValue
            });
            return this;
        }
    }
}
