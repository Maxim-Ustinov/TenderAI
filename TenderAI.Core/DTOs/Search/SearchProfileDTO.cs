using TenderAI.Core.Entities;
namespace TenderAI.Core.DTOs
{
public class SearchProfileDTO
{
    public string? Name { get; set; }
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string? RawQuery { get; set; }
    public string? ParsedParams { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool NotificationsEnabled { get; set; } = false;
    public string? MinProfitability { get; set; } // "high", "medium", "low"
}
}