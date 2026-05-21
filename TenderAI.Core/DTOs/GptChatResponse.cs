namespace TenderAI.Core.DTOs
{
    public class GptChatResponse
    {
        public string Reply { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        // Регионы внутри — названиями, не кодами. См. GptChatFilters.
        public GptChatFilters? NewFilters { get; set; }
    }
}
