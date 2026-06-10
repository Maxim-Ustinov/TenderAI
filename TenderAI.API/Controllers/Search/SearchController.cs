using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using TenderAI.Core.Entities;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TenderAI.Core.Interfaces;
using TenderAI.Core.DTOs;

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
    public IActionResult CreateProfile([FromBody] CreateSearchProfileDTO dto)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var name = string.IsNullOrWhiteSpace(dto.Name) ? "Новый профиль" : dto.Name.Trim();
        SearchProfile createProfile;
        try
        {
            createProfile = _searchProfileService.CreateProfile(userId, name);
        }
        catch (SearchProfileLimitException ex)
        {
            return StatusCode(403, new
            {
                error = "profile_limit",
                message = ex.Message,
                limit = ex.Limit,
                isPro = ex.IsPro
            });
        }
        return Ok(new SearchProfileDTO
        {
            Name = createProfile.Name,
            Id = createProfile.Id,
            UserId = createProfile.UserId,
            CreatedAt = createProfile.CreatedAt,
            IsActive = createProfile.IsActive,
            ParsedParams = createProfile.ParsedParams,
            RawQuery = createProfile.RawQuery,
            NotificationsEnabled = createProfile.NotificationsEnabled
        });
    }
    [HttpGet("GetProfiles")]
    public IActionResult FindProfiles()
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var allProfiles = _searchProfileService.GetByUserId(userId);
        var result = allProfiles.Select(p => new SearchProfileDTO
        {
            Name = p.Name,
            Id = p.Id,
            UserId = p.UserId,
            RawQuery = p.RawQuery,
            ParsedParams = p.ParsedParams,
            IsActive = p.IsActive,
            CreatedAt = p.CreatedAt,
            NotificationsEnabled = p.NotificationsEnabled
        }).ToList();
        return Ok(result);
    }

    [HttpDelete("{id}")]
    public IActionResult DeleteProfile(Guid id)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var ok = _searchProfileService.DeleteProfile(id, userId);
        if (!ok) return NotFound();
        return NoContent();
    }

    [HttpPut("{id}")]
    public IActionResult UpdateProfile(Guid id, [FromBody] UpdateSearchProfileDTO profileDTO)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        SearchProfile? updated;
        try
        {
            updated = _searchProfileService.UpdateProfile(id, profileDTO, userId);
        }
        catch (RegionCodesLimitException ex)
        {
            return StatusCode(403, new
            {
                error = "region_limit",
                message = ex.Message,
                limit = ex.Limit
            });
        }
        catch (NotificationProfileLimitException ex)
        {
            return StatusCode(403, new
            {
                error = "notification_profile_limit",
                message = ex.Message,
                limit = ex.Limit
            });
        }
        if (updated == null) return NotFound();
        return Ok(updated);
    }
}
