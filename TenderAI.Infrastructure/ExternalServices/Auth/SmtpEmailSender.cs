using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class SmtpEmailSender : IEmailSender
    {
        private readonly IConfiguration _cfg;

        public SmtpEmailSender(IConfiguration cfg)
        {
            _cfg = cfg;
        }

        public async Task SendVerificationCode(string email, string code)
        {
            await SendAsync(
                email,
                "Код подтверждения TenderScope",
                $"Ваш код подтверждения: {code}\n\n" +
                "Код действителен 5 минут. Если вы не запрашивали регистрацию — проигнорируйте это письмо.",
                $"""
                <div style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif; max-width: 480px; margin: 0 auto; padding: 24px;">
                  <h2 style="margin: 0 0 16px; color: #1a1b1f;">Код подтверждения</h2>
                  <p style="color: #5c5f66; font-size: 14px; line-height: 1.5;">
                    Введите этот код в приложении TenderScope:
                  </p>
                  <div style="margin: 24px 0; padding: 20px; background: #f7f8fa; border-radius: 12px; text-align: center;">
                    <span style="font-size: 32px; font-weight: 700; letter-spacing: 8px; color: #4f7cff;">{code}</span>
                  </div>
                  <p style="color: #8b8e96; font-size: 12px; line-height: 1.5;">
                    Код действителен 5 минут. Если вы не запрашивали регистрацию — проигнорируйте это письмо.
                  </p>
                </div>
                """);
        }

        public async Task SendAsync(string email, string subject, string textBody, string? htmlBody = null)
        {
            var host = _cfg["Smtp:Host"] ?? throw new InvalidOperationException("Smtp:Host not configured");
            var port = int.Parse(_cfg["Smtp:Port"] ?? "465");
            var user = _cfg["Smtp:Username"] ?? throw new InvalidOperationException("Smtp:Username not configured");
            var pass = _cfg["Smtp:Password"] ?? throw new InvalidOperationException("Smtp:Password not configured");
            var from = _cfg["Smtp:From"] ?? user;
            var fromName = _cfg["Smtp:FromName"] ?? "TenderScope";

            var msg = new MimeMessage();
            msg.From.Add(new MailboxAddress(fromName, from));
            msg.To.Add(MailboxAddress.Parse(email));
            msg.Subject = subject;

            msg.Body = new BodyBuilder
            {
                TextBody = textBody,
                HtmlBody = htmlBody,
            }.ToMessageBody();

            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(host, port, SecureSocketOptions.SslOnConnect);
            await smtp.AuthenticateAsync(user, pass);
            await smtp.SendAsync(msg);
            await smtp.DisconnectAsync(true);
        }
    }
}
