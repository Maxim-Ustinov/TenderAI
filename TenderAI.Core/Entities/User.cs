namespace TenderAI.Core.Entities
{
    public class User
    {
        public DateTime CreatedAt { get; set; }
        public Guid Id { get; set; }
        public List<SearchProfile> SearchProfiles { get; set; }
        public string Email { get; set; }
        public string PasswordHash { get; set; }
        public string Name { get; set; }
        public bool NotificationsEnabled { get; set; } = false;
        public int DailyChatCount { get; set; } = 0;
        public DateTime? ChatCountResetAt { get; set; }
        public bool IsPro { get; set; } = false;
        public DateTime? ProExpiresAt { get; set; }
    }
}
