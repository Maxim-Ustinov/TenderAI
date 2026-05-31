using Hangfire;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Jobs
{
    // Шлёт data-only push с type=force_logout на конкретный FCM-токен.
    // Enqueue'ится из AuthService.Login со старым FcmToken пользователя
    // в момент логина с нового устройства — старое устройство получает
    // моментальный разлогин, не дожидаясь следующего HTTP-запроса.
    //
    // НЕ обнуляет User.FcmToken: на момент выполнения job новый клиент уже
    // мог зарегистрировать свой токен через /api/notification/token, и мы
    // снесли бы токен текущего активного устройства.
    public class ForceLogoutPushJob
    {
        private readonly IPushSender _pushSender;
        private readonly ILogger<ForceLogoutPushJob> _logger;

        public ForceLogoutPushJob(
            IPushSender pushSender,
            ILogger<ForceLogoutPushJob> logger)
        {
            _pushSender = pushSender;
            _logger = logger;
        }

        [AutomaticRetry(Attempts = 2, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run(string oldFcmToken)
        {
            if (string.IsNullOrWhiteSpace(oldFcmToken)) return;

            var result = await _pushSender.SendForceLogoutAsync(oldFcmToken);
            _logger.LogInformation(
                "ForceLogoutPushJob: result={Result}",
                result);
        }
    }
}
