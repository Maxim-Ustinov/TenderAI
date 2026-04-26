using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TenderAI.Core.Entities;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TenderAI.Core.DTOs;

[ApiController]
[Route("api/tenders")]

[Authorize]
public class TenderController : ControllerBase
{
    private readonly TenderService _tenderService;
    public TenderController(TenderService tenderService)
    {
        _tenderService = tenderService;
    }

    [HttpGet("TendersFeed")]
    public ActionResult<PagedResult<Tender>> GetTendersForUser([FromQuery, BindRequired] Guid profileId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        return Ok(_tenderService.GetTendersForUser(userId, profileId, page, pageSize));
    }

    [HttpGet("{id}")]
    public ActionResult<Tender> GetById(Guid id)
    {
        var tender = _tenderService.GetById(id);
        if (tender == null) return NotFound();
        return Ok(tender);
    }
}