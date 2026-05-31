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

        // Версия активной сессии. Инкрементируется при каждом успешном Login/Register.
        // Каждый выданный JWT содержит claim "tver" с этим значением; при валидации
        // токена в middleware значение сверяется с актуальным из БД (через кэш).
        // Несовпадение → 401 session_revoked → старое устройство получает разлогин.
        // Старт с 0 (и миграция backfill'ит существующих в 0): уже выданные JWT
        // без claim "tver" читаются как 0 и совпадают → на деплое никого не кикает.
        // Single-session включается с первого нового Login (0→1 вытесняет старое).
        public int TokenVersion { get; set; } = 0;
    }
}
