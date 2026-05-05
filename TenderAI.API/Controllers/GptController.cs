using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using TenderAI.Core.Services;
using TenderAI.Core.Interfaces;
using TenderAI.Core.DTOs;
using System.Text.Json;
using TenderAI.Core.Entities;

namespace TenderAI.API.Controllers
{
    [ApiController]
    [Route("api/gpt")]
    [Authorize]
    public class GptController : ControllerBase
    {
        private const int FREE_DAILY_LIMIT = 3;
        private readonly TenderService _tenderService;
        private readonly GptService _gptService;
        private readonly ISearchRepository _searchRepository;
        private readonly IUserRepository _userRepository;
        private readonly IPersonalScoreRepository _personalScoreRepository;

        public GptController(
            TenderService tenderService,
            GptService gptService,
            ISearchRepository searchRepository,
            IUserRepository userRepository,
            IPersonalScoreRepository personalScoreRepository)
        {
            _tenderService = tenderService;
            _gptService = gptService;
            _searchRepository = searchRepository;
            _userRepository = userRepository;
            _personalScoreRepository = personalScoreRepository;
        }

        [EnableRateLimiting("chat")]
        [HttpPost("chat/{profileId:guid}")]
        public async Task<IActionResult> Chat(Guid profileId, [FromBody] ChatRequestDTO dto)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            var profile = _searchRepository.GetByIdForUser(profileId, userId);
            if (profile == null) return NotFound();

            var user = _userRepository.GetById(userId);
            if (user == null) return Unauthorized();

            var today = DateTime.UtcNow.Date;
            if (user.ChatCountResetAt == null || user.ChatCountResetAt < today)
            {
                user.DailyChatCount = 0;
                user.ChatCountResetAt = today;
            }

            var isPro = user.IsPro && (user.ProExpiresAt == null || user.ProExpiresAt > DateTime.UtcNow);
            if (!isPro && user.DailyChatCount >= FREE_DAILY_LIMIT)
                return StatusCode(429, new { error = "Дневной лимит исчерпан. Оформите Pro-подписку." });

            var result = await _gptService.ChatReply(profile, dto.History, dto.Message);
            if (result == null) return StatusCode(502, new { error = "GPT недоступен, попробуйте позже" });

            if (result.ProfileUpdated && result.NewFilters != null)
            {
                profile.ParsedParams = JsonSerializer.Serialize(result.NewFilters);
                _searchRepository.Update(profile);

                var paged = _tenderService.GetTendersForUser(userId, profileId, page: 1, pageSize: 20);
                result.Tenders = paged.Items;

                if (isPro && paged.Items.Any())
                {
                    var scores = await _gptService.ScorePersonalBatch(profile, dto.History, paged.Items);
                    if (scores != null && scores.Any())
                    {
                        var entities = scores.Select(s => new PersonalTenderScore
                        {
                            Id = Guid.NewGuid(),
                            ProfileId = profileId,
                            TenderId = s.TenderId,
                            WinChance = s.WinChance,
                            Reasoning = s.Reasoning,
                            CreatedAt = DateTime.UtcNow
                        });
                        _personalScoreRepository.ReplaceForProfile(profileId, entities);
                        result.Scores = scores;
                    }
                }
            }

            user.DailyChatCount++;
            _userRepository.Update(user);

            return Ok(result);


        }
    }
}
