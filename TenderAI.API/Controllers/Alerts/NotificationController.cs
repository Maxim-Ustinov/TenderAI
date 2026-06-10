using Hangfire;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Jobs;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationController : ControllerBase
{
    private readonly IUserRepository _userRepository;

    public NotificationController(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    // Регистрация FCM-токена устройства. Клиент шлёт его при логине / старте
    // приложения и при ротации токена самим FCM. Хранится один токен на юзера —
    // см. план single-device session: активное устройство всегда одно.
    // Не PRO-gated: токен безвреден сам по себе, а ограничения применяет
    // NotificationJob (Free — один профиль, Pro — все включённые профили).
    [HttpPost("register-token")]
    public IActionResult RegisterToken([FromBody] RegisterFcmTokenDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Token))
            return BadRequest(new { error = "token_required", message = "Токен устройства не передан." });

        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var user = _userRepository.GetById(userId);
        if (user == null) return Unauthorized();

        var newToken = dto.Token.Trim();
        var oldToken = user.FcmToken;

        // Single-session force_logout: если на юзере уже висел FCM-токен ОТЛИЧНЫЙ
        // от пришедшего — значит сейчас регистрируется новое устройство, а старое
        // ещё активно с прошлым токеном. Шлём ему data-only push, чтобы оно
        // мгновенно разлогинилось.
        //
        // Делаем именно ЗДЕСЬ, а не в AuthController.Login: на момент login бэк
        // ещё не знает FCM-токен нового устройства, и если слать на user.FcmToken
        // прямо там — попадём в собственный телефон при relogin / переустановке.
        if (!string.IsNullOrWhiteSpace(oldToken) && oldToken != newToken)
        {
            BackgroundJob.Enqueue<ForceLogoutPushJob>(j => j.Run(oldToken));
        }

        user.FcmToken = newToken;
        _userRepository.Update(user);
        return NoContent();
    }

    // Выход из аккаунта на устройстве: отвязываем FCM-токен, пока JWT ещё
    // доступен. Иначе старый пользователь мог бы продолжить получать push на
    // это устройство после logout.
    [HttpDelete("register-token")]
    [HttpPost("unregister-token")]
    public IActionResult UnregisterToken()
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var user = _userRepository.GetById(userId);
        if (user == null) return Unauthorized();

        user.FcmToken = null;
        _userRepository.Update(user);
        return NoContent();
    }
}
