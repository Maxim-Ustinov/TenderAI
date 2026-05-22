namespace TenderAI.Core.Entities
{
    public class SearchProfile
    {
        public string? Name { get; set; }
        public Guid Id { get; set; }
        public Guid UserId { get; set; } 
        public User? User{ get; set; }
        public string? RawQuery { get; set; }
        public string? ParsedParams { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool NotificationsEnabled { get; set; } = false;
        // Момент включения уведомлений. NotificationJob шлёт только тендеры,
        // опубликованные ПОСЛЕ этой отметки — защита от залпа по всей истории.
        public DateTime? NotificationsEnabledAt { get; set; }
        public int? MinProfitability { get; set; } // "high", "medium", "low"
    }
}