namespace TenderAI.Core.Interfaces
{
    public enum PushResult
    {
        Sent,         // доставлено в FCM
        InvalidToken, // токен мёртв (приложение удалено/переустановлено) — обнулить FcmToken
        Failed        // прочая ошибка (сеть, FCM недоступен, Firebase не сконфигурён)
    }

    // Отправка push-уведомления на устройство через FCM.
    public interface IPushSender
    {
        Task<PushResult> SendAsync(
            string token,
            string title,
            string body,
            IReadOnlyDictionary<string, string>? data = null);
    }
}
