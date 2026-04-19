using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using TenderAI.Core.Entities;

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
    public ActionResult GetTendersForUser([FromQuery] Guid? profileId)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        return Ok(_tenderService.GetTendersForUser(userId, profileId));
    }

    [HttpGet("{id}")]
    public ActionResult<Tender> GetById(Guid id)
    {
        var tender = _tenderService.GetById(id);
        if (tender == null) return NotFound();
        return Ok(tender);
    }
}