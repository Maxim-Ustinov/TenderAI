using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using TenderAI.Core.Services;
using TenderAI.Core.Interfaces;
using TenderAI.Core.DTOs;
using System.Text.Json;

namespace TenderAI.API.Controllers
{
    [ApiController]
    [Route("api/gpt")]
    [Authorize]
    public class GptController : ControllerBase
    {
        private const int FREE_DAILY_LIMIT = 3;

        private readonly GptService _gptService;
        private readonly ISearchRepository _searchRepository;
        private readonly IUserRepository _userRepository;

        public GptController(
            GptService gptService,
            ISearchRepository searchRepository,
            IUserRepository userRepository)
        {
            _gptService = gptService;
            _searchRepository = searchRepository;
            _userRepository = userRepository;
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
            }

            user.DailyChatCount++;
            _userRepository.Update(user);

            return Ok(result);

        }

        [EnableRateLimiting("chat")]
        [HttpPost("apply/{profileId:guid}")]
        public async Task<IActionResult> Apply(Guid profileId, [FromBody] ChatHistoryDTO dto)
        {
            var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            var profile = _searchRepository.GetByIdForUser(profileId, userId);
            if (profile == null) return NotFound();

            var extracted = await _gptService.ApplyChatToProfile(profile, dto.History);
            if (extracted == null) return StatusCode(502, new { error = "GPT недоступен, попробуйте позже" });

            profile.ParsedParams = extracted;
            _searchRepository.Update(profile);

            return Ok(new { parsedParams = extracted });
        }
    }
}
