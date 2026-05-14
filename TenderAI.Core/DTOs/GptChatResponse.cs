namespace TenderAI.Core.DTOs
{
    public class GptChatResponse
    {
        public string Reply { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public ParsedSearchParams? NewFilters { get; set; }
    }
}
