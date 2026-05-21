namespace TenderAI.Core.DTOs
{
public class UserDTO
{
    public Guid Id { get; set; }
    public string Email { get; set; }
    public string Name { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool NotificationsEnabled { get; set; } = false;
    public bool IsPro { get; set; } = false;
    public DateTime? ProExpiresAt { get; set; }
}
}
