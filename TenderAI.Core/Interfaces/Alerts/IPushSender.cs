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

        // Data-only push с type=force_logout — фронт перехватывает и тут же
        // удаляет токен/редиректит на /login. Без Notification-блока, чтобы
        // пользователь не видел системный баннер. Используется в single-session
        // flow при логине на новом устройстве: старое устройство получает
        // моментальный разлогин, не дожидаясь следующего HTTP-запроса.
        Task<PushResult> SendForceLogoutAsync(string token);
    }
}
