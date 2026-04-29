using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

[ApiController]
[Route("api/storage")]
[Authorize]
public class SavedController : ControllerBase
{
    private readonly SavedService _savedService;
    public SavedController(SavedService savedService)
    {
        _savedService = savedService;
    }

    [HttpPost("Save/{tenderId:guid}")]
    public IActionResult AddTender(Guid tenderId)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        _savedService.Add(userId, tenderId);
        return NoContent();
    }

    [HttpDelete("{tenderId:guid}")]
    public IActionResult Delete(Guid tenderId)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        _savedService.Delete(userId, tenderId);
        return NoContent();
    }

    [HttpGet("GetSaved")]
    public IActionResult GetByUserId()
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var savedTender = _savedService.GetByUserId(userId);
        return Ok(savedTender);
    }
}
