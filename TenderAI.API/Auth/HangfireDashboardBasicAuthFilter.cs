using System.Text;
using Hangfire;
using Hangfire.Dashboard;

namespace TenderAI.API.Auth
{
    // Защита Hangfire dashboard простой Basic Auth (админ-доступ).
    // Логин/пароль — из конфигурации (Hangfire:DashboardUser /
    // Hangfire:DashboardPassword): в dev из user-secrets, на проде из env;
    // в appsettings класть НЕЛЬЗЯ.
    //
    // Fail-closed: если пароль не задан — дашборд закрыт для всех (лучше
    // потерять доступ, чем случайно открыть его в проде).
    //
    // Localhost-байпас намеренно НЕ делаем: за обратным прокси без
    // ForwardedHeaders RemoteIpAddress = адрес прокси (часто localhost),
    // что открыло бы дашборд всем. Basic Auth безопасен независимо от прокси
    // (при HTTPS на проде).
    public class HangfireDashboardBasicAuthFilter : IDashboardAuthorizationFilter
    {
        private readonly string? _user;
        private readonly string? _password;

        public HangfireDashboardBasicAuthFilter(string? user, string? password)
        {
            _user = user;
            _password = password;
        }

        public bool Authorize(DashboardContext context)
        {
            var http = context.GetHttpContext();

            if (string.IsNullOrEmpty(_password))
                return Challenge(http);

            var header = http.Request.Headers["Authorization"].ToString();
            if (header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var raw = Encoding.UTF8.GetString(
                        Convert.FromBase64String(header["Basic ".Length..].Trim()));
                    var sep = raw.IndexOf(':');
                    if (sep > 0
                        && FixedEquals(raw[..sep], _user ?? string.Empty)
                        && FixedEquals(raw[(sep + 1)..], _password))
                    {
                        return true;
                    }
                }
                catch (FormatException)
                {
                    // битый base64 — уходим в Challenge ниже
                }
            }

            return Challenge(http);
        }

        private static bool Challenge(HttpContext http)
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            http.Response.Headers["WWW-Authenticate"] = "Basic realm=\"Hangfire\"";
            return false;
        }

        // Сравнение без раннего выхода (мелкая защита от тайминг-атаки).
        private static bool FixedEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
