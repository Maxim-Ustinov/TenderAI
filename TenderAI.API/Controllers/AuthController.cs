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

    public AuthController(
        AuthService authService,
        EmailVerificationService emailVerification,
        ICaptchaValidator captcha)
    {
        _authService = authService;
        _emailVerification = emailVerification;
        _captcha = captcha;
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
        else
        {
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
