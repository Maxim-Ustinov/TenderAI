using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TenderAI.Core.DTOs;
using TenderAI.Core.Constants;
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
    public ActionResult<PagedResult<Tender>> GetTendersForUser(
        [FromQuery, BindRequired] Guid profileId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] TenderFeedSort sort = TenderFeedSort.Newest)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var result = _tenderService.GetTendersForUser(userId, profileId, page, pageSize, sort);
        var user = _userRepository.GetById(userId);
        if (!PlanLimits.HasActivePro(user))
        {
            foreach (var tender in result.Items)
                StripDeepAnalysis(tender);
        }
        return Ok(result);
    }

    [HttpGet("{id}")]
    public ActionResult<Tender> GetById(Guid id)
    {
        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var tender = _tenderService.GetById(id);
        if (tender == null) return NotFound();
        var user = _userRepository.GetById(userId);
        if (!PlanLimits.HasActivePro(user))
            StripDeepAnalysis(tender);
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
        if (!PlanLimits.HasActivePro(user))
            return StatusCode(403, new { error = "pro_only", message = "Глубокий анализ доступен только для PRO-статуса." });

        var tender = _tenderService.GetById(id);
        if (tender == null) return NotFound();

        // Имеет смысл переанализировать только успешно проанализированные ранее
        if (tender.TenderScore?.DeepStatus != "done")
            return BadRequest(new { error = "not_yet_analyzed", deepStatus = tender.TenderScore?.DeepStatus });

        BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(id, true));
        return Accepted(new { status = "enqueued", tenderId = id });
    }

    private static void StripDeepAnalysis(Tender tender)
    {
        var score = tender.TenderScore;
        if (score == null) return;

        var hasFreeScore = score.DeepStatus == "preliminary"
            || score.DeepStatus == "done";

        score.OverallScore = null;
        score.ScoreBreakdown = null;
        score.Summary = null;
        score.TechnicalRequirements = null;
        score.Risks = null;
        score.RequirementsForBidder = null;
        score.Recommendation = null;
        score.Confidence = null;
        score.DeepAnalyzedAt = null;
        score.DeepStatus = hasFreeScore ? "preliminary" : null;
        score.AttachmentsFingerprint = null;
        score.TokensUsed = null;
    }
}
