using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using TenderAI.Core.Entities;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

[ApiController]
[Route("api/search")]

[Authorize]
public class SearchController : ControllerBase
{
    private readonly SearchProfileService _searchProfileService;
    public SearchController(SearchProfileService searchProfileService)
    {
        _searchProfileService = searchProfileService;
    }
    [HttpPost("Create")]
    public IActionResult CreateProfile([FromBody] string rawQuery)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var createProfile = _searchProfileService.CreateProfile(userId, rawQuery);
        return Ok(new SearchProfileDTO
        {
            Id = createProfile.Id,
            UserId = createProfile.UserId,
            CreatedAt = createProfile.CreatedAt,
            IsActive = createProfile.IsActive,
            ParsedParams = createProfile.ParsedParams,
            RawQuery = rawQuery
        }
        );
    }
    [HttpGet("GetProfiles")]
    public IActionResult FindProfiles()
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var allProfiles = _searchProfileService.GetByUserId(userId);
        return Ok(allProfiles);
    }

    [HttpDelete("{id}")]
    public IActionResult DeleteProfile(Guid id)
    {
        _searchProfileService.DeleteProfile(id);
        return NoContent();
    }
}