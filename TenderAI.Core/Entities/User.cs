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
        public bool NotificationsEnabled { get; set; } = true;
    }
}