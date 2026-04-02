using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using TenderAI.Core.Entities;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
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

    public IActionResult Toggle([FromBody] bool enabled)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        _userRepository.UpdateNotifications(userId, enabled);
        return NoContent();
    }
}