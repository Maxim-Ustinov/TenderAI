using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TenderAI.Core.DTOs;
using TenderAI.Infrastructure.Jobs;
using Hangfire;

[ApiController]
[Route("api/tenders")]
[Authorize]
public class TenderController : ControllerBase
{
    private readonly TenderService _tenderService;
    private readonly IUserRepository _userRepository;

    public TenderController(TenderService tenderService, IUserRepository userRepository)
    {
        _tenderService = tenderService;
        _userRepository = userRepository;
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

    // POST /api/tenders/{id}/request-reanalysis
    // Pro-фича: пользователь может принудительно перезапустить глубокий анализ
    // (например если ему кажется что данные устарели). Внутри DeepAnalysisJob сравнит
    // fingerprint — если документы не менялись, GPT не дёрнется, юзеру вернётся свежий timestamp.
    [HttpPost("{id}/request-reanalysis")]
    [EnableRateLimiting("reanalysis")]
    public IActionResult RequestReanalysis(Guid id)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var user = _userRepository.GetById(userId);
        if (user == null) return Unauthorized();

        // Pro-only — Free-юзерам недоступно
        if (!user.IsPro || (user.ProExpiresAt.HasValue && user.ProExpiresAt.Value < DateTime.UtcNow))
            return StatusCode(403, new { error = "pro_only" });

        var tender = _tenderService.GetById(id);
        if (tender == null) return NotFound();

        // Имеет смысл переанализировать только успешно проанализированные ранее
        if (tender.TenderScore?.DeepStatus != "done")
            return BadRequest(new { error = "not_yet_analyzed", deepStatus = tender.TenderScore?.DeepStatus });

        BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(id, true));
        return Accepted(new { status = "enqueued", tenderId = id });
    }
}