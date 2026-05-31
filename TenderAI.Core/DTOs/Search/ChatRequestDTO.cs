using System.ComponentModel.DataAnnotations;
namespace TenderAI.Core.DTOs
{
public class ChatRequestDTO
{
    [Required]
    [MaxLength(250)]
    public string Message { get; set; }
    public List<ChatMessageDTO> History { get; set; } = new();
}
}