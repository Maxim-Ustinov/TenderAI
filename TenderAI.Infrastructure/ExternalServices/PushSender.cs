using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.ExternalServices
{
    // Отправитель push через FCM (FirebaseAdmin SDK). FirebaseApp инициализируется
    // один раз на старте в Program.cs из service-account.json. Если ключа нет —
    // FirebaseApp.DefaultInstance == null, отправка тихо пропускается.
    public class PushSender : IPushSender
    {
        private readonly ILogger<PushSender> _log;

        public PushSender(ILogger<PushSender> log)
        {
            _log = log;
        }

        public async Task<PushResult> SendAsync(
            string token,
            string title,
            string body,
            IReadOnlyDictionary<string, string>? data = null)
        {
            if (FirebaseApp.DefaultInstance == null)
            {
                _log.LogDebug("PushSender: Firebase not initialized — push skipped");
                return PushResult.Failed;
            }

            var message = new Message
            {
                Token = token,
                Notification = new Notification { Title = title, Body = body },
                Data = data?.ToDictionary(kv => kv.Key, kv => kv.Value),
            };

            try
            {
                await FirebaseMessaging.DefaultInstance.SendAsync(message);
                return PushResult.Sent;
            }
            catch (FirebaseMessagingException ex) when (
                ex.MessagingErrorCode == MessagingErrorCode.Unregistered
                || ex.MessagingErrorCode == MessagingErrorCode.InvalidArgument)
            {
                // Токен больше не действителен — вызывающий код обнулит User.FcmToken.
                _log.LogInformation("PushSender: dead token (code={Code})", ex.MessagingErrorCode);
                return PushResult.InvalidToken;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "PushSender: send failed");
                return PushResult.Failed;
            }
        }
    }
}
