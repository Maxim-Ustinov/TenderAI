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
        public int DailyChatCount { get; set; } = 0;
        public DateTime? ChatCountResetAt { get; set; }
        public bool IsPro { get; set; } = false;
        public DateTime? ProExpiresAt { get; set; }
        // FCM-токен устройства для push-уведомлений. Один на юзера —
        // активное устройство всегда одно (см. план single-device session).
        public string? FcmToken { get; set; }
    }
}
