using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using Microsoft.AspNetCore.RateLimiting;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly EmailVerificationService _emailVerification;
    private readonly ICaptchaValidator _captcha;

    private readonly IUserRepository _users;

    public AuthController(
        AuthService authService,
        EmailVerificationService emailVerification,
        ICaptchaValidator captcha,
        IUserRepository users)
    {
        _authService = authService;
        _emailVerification = emailVerification;
        _captcha = captcha;
        _users = users;
    }

    [EnableRateLimiting("auth")]
    [HttpPost("send-code")]
    public async Task<IActionResult> SendCode([FromBody] SendCodeRequest request)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var captchaOk = await _captcha.Validate(request.CaptchaToken ?? "", ip);
        if (!captchaOk)
            return StatusCode(403, new { error = "captcha_failed", message = "Не удалось пройти проверку. Попробуйте ещё раз" });

        var result = await _emailVerification.SendCode(request.Email);
        if (!result.Success)
        {
            if (result.Error == "too_soon")
                return StatusCode(429, new
                {
                    error = "too_soon",
                    retryAfterSeconds = result.RetryAfterSeconds,
                    message = $"Запросить новый код можно через {result.RetryAfterSeconds} сек"
                });
            return StatusCode(502, new { error = "send_failed", message = "Не удалось отправить письмо. Попробуйте позже" });
        }
        return NoContent();
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        AuthResult result;
        try
        {
            result = await _authService.Register(request.Email, request.Name, request.Password, request.Code);
        }
        catch (InvalidCodeException ex)
        {
            return BadRequest(new
            {
                error = ex.Reason,
                attemptsLeft = ex.AttemptsLeft,
                message = ex.Reason switch
                {
                    "expired_or_missing" => "Код истёк. Запросите новый",
                    "wrong_code" => $"Неверный код. Осталось попыток: {ex.AttemptsLeft ?? 0}",
                    _ => "Неверный код"
                }
            });
        }
        catch (Exception ex) when (ex.Message == "Email already exists")
        {
            return Conflict(new { message = "Email уже занят" });
        }
        return Ok(new
    {
            Token = result.Token,
            User = new UserDTO
            {
                Id = result.User.Id,
                Email = result.User.Email,
                Name = result.User.Name,
                IsPro = result.User.IsPro,
                ProExpiresAt = result.User.ProExpiresAt,
                CreatedAt = result.User.CreatedAt
            }
        });
    }

    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        var result = _authService.Login(request.Email, request.Password);
        if (result == null)
        {
            return BadRequest("Неверный Email или пароль");
        }

        // NB: force_logout push НЕ отправляется здесь. В Login бэк ещё не знает
        // FCM-токен нового устройства — он придёт отдельным запросом
        // /api/notifications/register-token. Если слать push на user.FcmToken
        // сейчас, мы попадём в свой же телефон (при relogin на том же устройстве
        // или после переустановки). Enqueue живёт в NotificationController, где
        // можно сравнить новый и старый токены.
        return Ok(new
        {
            Token = result.Token,
            User = new UserDTO
            {
                Id = result.User.Id,
                Email = result.User.Email,
                Name = result.User.Name,
                IsPro = result.User.IsPro,
                ProExpiresAt = result.User.ProExpiresAt,
                CreatedAt = result.User.CreatedAt
            }
        });
    }

    // Явный выход с отзывом текущей сессии на сервере. [Authorize] даёт нам
    // userId из токена и гоняет запрос через TokenVersionValidator. Logout
    // бампит TokenVersion → этот же токен на следующем запросе получит 401.
    [Authorize]
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        _authService.Logout(userId);
        return NoContent();
    }

    // Лёгкая проверка «я ещё валиден?» для фронта. Полезно при resume из background
    // и для UI: получить актуальные isPro/proExpiresAt без полного re-login.
    // Защищён [Authorize] — проходит через TokenVersionValidator, при отозванной
    // сессии вернёт 401 с reason=session_revoked.
    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var user = _users.GetById(userId);
        if (user == null) return NotFound();

        return Ok(new UserDTO
        {
            Id = user.Id,
            Email = user.Email,
            Name = user.Name,
            IsPro = user.IsPro,
            ProExpiresAt = user.ProExpiresAt,
            CreatedAt = user.CreatedAt
        });
    }

    [Authorize]
    [EnableRateLimiting("auth")]
    [HttpDelete("account")]
    public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountRequest? request)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var result = await _authService.DeleteAccount(
            userId,
            request?.Password,
            request?.Confirmation);

        return result switch
        {
            DeleteAccountResult.Deleted => NoContent(),
            DeleteAccountResult.NotFound => NotFound(),
            DeleteAccountResult.InvalidConfirmation => BadRequest(new
            {
                error = "invalid_confirmation",
                message = "Укажите пароль от аккаунта или введите «Подтверждаю»."
            }),
            _ => StatusCode(500)
        };
    }
}
