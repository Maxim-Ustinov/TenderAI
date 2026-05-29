using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using TenderAI.Core.Services;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Constants;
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
        // camelCase — чтобы сохранённый ParsedParams читали и фронт (чипы фильтров),
        // и TenderService одинаково. Без этого Serialize пишет PascalCase, и
        // ParsedSearchParams.fromJson на фронте не находит ключи → фильтры не видны.
        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly TenderService _tenderService;
        private readonly TenderChatGptService _gptService;
        private readonly ISearchRepository _searchRepository;
        private readonly IUserRepository _userRepository;
        private readonly IPersonalScoreRepository _personalScoreRepository;

        public GptController(
            TenderService tenderService,
            TenderChatGptService gptService,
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

            var isPro = PlanLimits.HasActivePro(user);
            if (!isPro && user.DailyChatCount >= PlanLimits.FreeDailyChatLimit)
            {
                return StatusCode(429, new
                {
                    error = "daily_limit",
                    message = "Дневной лимит чата исчерпан. Чат без ограничений доступен для PRO-статуса.",
                    limit = PlanLimits.FreeDailyChatLimit,
                    used = user.DailyChatCount,
                    resetAt = today.AddDays(1)
                });
            }

            var result = await _gptService.ChatReply(profile, dto.History, dto.Message);
            if (result == null) return StatusCode(502, new { error = "GPT недоступен, попробуйте позже" });

            if (result.ProfileUpdated && result.NewFilters != null)
            {
                var previewCount = _tenderService.Count(result.NewFilters);
                if (previewCount == 0)
                {
                    result.NoResults = true;
                    result.ProfileUpdated = false;
                    result.NewFilters = null;
                    result.Reply = "По таким параметрам тендеров не найдено. Попробуйте расширить регион, поднять диапазон цен или смягчить фильтр рентабельности.";
                }
                else
                {
                    profile.ParsedParams = JsonSerializer.Serialize(result.NewFilters, JsonOpts);
                    _searchRepository.Update(profile);

                    result.AppliedFiltersSummary = SummarizeFilters(result.NewFilters);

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
            }

            user.DailyChatCount++;
            _userRepository.Update(user);

            return Ok(result);
        }

        private static string? SummarizeFilters(ParsedSearchParams p)
        {
            var parts = new List<string>();

            if (p.LawType.Any()) parts.Add(string.Join("/", p.LawType));
            if (p.Keywords.Any()) parts.Add(string.Join(", ", p.Keywords.Take(3)));
            if (p.RegionCodes.Any())
            {
                var names = p.RegionCodes.Take(3).Select(code =>
                {
                    var name = RegionMap.NameToCode.FirstOrDefault(r => r.Value == code).Key;
                    if (string.IsNullOrEmpty(name)) return code;
                    return name.Replace(" Респ", "").Replace(" обл", "").Replace(" АО", "").Replace(" край", "");
                });
                parts.Add(string.Join(", ", names));
            }
            if (p.Stage.Any()) parts.Add(string.Join(", ", p.Stage));
            if (p.PriceFrom.HasValue && p.PriceTo.HasValue)
                parts.Add($"{FormatPrice(p.PriceFrom.Value)} — {FormatPrice(p.PriceTo.Value)}");
            else if (p.PriceFrom.HasValue)
                parts.Add($"от {FormatPrice(p.PriceFrom.Value)}");
            else if (p.PriceTo.HasValue)
                parts.Add($"до {FormatPrice(p.PriceTo.Value)}");
            if (p.MinProfitability.HasValue) parts.Add($"профит ≥ {p.MinProfitability}");
            if (p.MaxCompetition.HasValue) parts.Add($"конкуренция ≤ {p.MaxCompetition}");

            return parts.Count == 0 ? null : string.Join(" • ", parts);
        }

        private static string FormatPrice(decimal price)
        {
            if (price >= 1_000_000m) return $"{price / 1_000_000m:0.#} млн ₽";
            if (price >= 1_000m) return $"{price / 1_000m:0.#} тыс ₽";
            return $"{price:0} ₽";
        }
    }
}
