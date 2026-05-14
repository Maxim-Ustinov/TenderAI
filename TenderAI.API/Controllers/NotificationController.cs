using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;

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

    [HttpPost("toggle")]
    public IActionResult Toggle([FromBody] ToggleNotificationsDto dto)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        _userRepository.UpdateNotifications(userId, dto.Enabled);
        return NoContent();
    }
}
