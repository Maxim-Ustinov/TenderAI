using TenderAI.Core.Entities;
namespace TenderAI.Core.DTOs
{
public class UpdateSearchProfileDTO
{
    public string? Name { get; set; }
    public string? ParsedParams { get; set; }
    public bool? NotificationsEnabled { get; set; }
}
}