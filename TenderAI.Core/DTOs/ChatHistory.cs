namespace TenderAI.Core.DTOs
{
    public class ChatHistoryDTO
    {
        public List<ChatMessageDTO> History { get; set; } = new();
    }
}
