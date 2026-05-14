using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public class TenderService
    {
        private const string DB_SUMMARY_CACHE_KEY = "db_summary_v1";
        private static readonly TimeSpan DB_SUMMARY_TTL = TimeSpan.FromMinutes(5);

        private readonly ILogger<TenderService> _logger;
        private readonly ITenderRepository _tenderRepository;
        private readonly ISearchRepository _searchRepository;
        private readonly ISavedRepository _savedRepository;
        private readonly IMemoryCache _cache;

        public TenderService(
            ILogger<TenderService> logger,
            ITenderRepository tenderRepository,
            ISearchRepository searchRepository,
            ISavedRepository savedRepository,
            IMemoryCache cache)
        {
            _logger = logger;
            _tenderRepository = tenderRepository;
            _searchRepository = searchRepository;
            _savedRepository = savedRepository;
            _cache = cache;
        }

        public PagedResult<Tender> GetTendersForUser(Guid userId, Guid profileId, int page = 1, int pageSize = 20)
        {
            if (pageSize > 100) pageSize = 100;
            if (pageSize < 1) pageSize = 20;
            if (page < 1) page = 1;

            var empty = new PagedResult<Tender> { Page = page, PageSize = pageSize };

            var profile = _searchRepository.GetByIdForUser(profileId, userId);

            if (profile == null || string.IsNullOrEmpty(profile.ParsedParams))
                return empty;

            var parsed = JsonSerializer.Deserialize<ParsedSearchParams>(
                profile.ParsedParams,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (parsed == null)
                return empty;

            var filtered = ApplyFilters(_tenderRepository.Query(), parsed);

            var total = filtered.Count();

            var items = filtered
                .OrderByDescending(t => t.PublishedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedResult<Tender>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                Total = total
            };
        }

        public Tender? GetById(Guid id)
        {
            return _tenderRepository.GetById(id);
        }

        public int Count(ParsedSearchParams filters)
        {
            return ApplyFilters(_tenderRepository.Query(), filters).Count();
        }

        public DatabaseSummary GetDatabaseSummary()
        {
            return _cache.GetOrCreate(DB_SUMMARY_CACHE_KEY, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = DB_SUMMARY_TTL;
                return BuildDatabaseSummary();
            })!;
        }

        private DatabaseSummary BuildDatabaseSummary()
        {
            var q = _tenderRepository.Query();

            var total = q.Count();

            var byLawType = q
                .Where(t => t.LawType != null)
                .GroupBy(t => t.LawType!)
                .Select(g => new { Key = g.Key, Count = g.Count() })
                .ToDictionary(x => x.Key, x => x.Count);

            var byStage = q
                .Where(t => t.Stage != null)
                .GroupBy(t => t.Stage!)
                .Select(g => new { Key = g.Key, Count = g.Count() })
                .ToDictionary(x => x.Key, x => x.Count);

            var topRegions = q
                .Where(t => t.RegionCode != null)
                .GroupBy(t => t.RegionCode!)
                .Select(g => new { Code = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .Take(15)
                .ToDictionary(x => x.Code, x => x.Count);

            var prices = q
                .Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice > 0)
                .Select(t => t.ContractPrice!.StartPrice)
                .ToList();

            decimal? priceMin = prices.Count > 0 ? prices.Min() : null;
            decimal? priceMax = prices.Count > 0 ? prices.Max() : null;
            decimal? priceMedian = null;
            if (prices.Count > 0)
            {
                prices.Sort();
                priceMedian = prices[prices.Count / 2];
            }

            var profitabilityBuckets = new Dictionary<string, int>
            {
                ["<30"] = q.Count(t => t.TenderScore != null && t.TenderScore.Profitability < 30),
                ["30-60"] = q.Count(t => t.TenderScore != null && t.TenderScore.Profitability >= 30 && t.TenderScore.Profitability < 60),
                ["60-80"] = q.Count(t => t.TenderScore != null && t.TenderScore.Profitability >= 60 && t.TenderScore.Profitability < 80),
                ["80+"] = q.Count(t => t.TenderScore != null && t.TenderScore.Profitability >= 80),
            };

            var competitionBuckets = new Dictionary<string, int>
            {
                ["<30"] = q.Count(t => t.TenderScore != null && t.TenderScore.Competition < 30),
                ["30-60"] = q.Count(t => t.TenderScore != null && t.TenderScore.Competition >= 30 && t.TenderScore.Competition < 60),
                ["60-80"] = q.Count(t => t.TenderScore != null && t.TenderScore.Competition >= 60 && t.TenderScore.Competition < 80),
                ["80+"] = q.Count(t => t.TenderScore != null && t.TenderScore.Competition >= 80),
            };

            var titles = q
                .Where(t => t.Title != null)
                .Select(t => t.Title!)
                .Take(5000)
                .ToList();

            var topKeywords = ExtractTopKeywords(titles, 30);

            return new DatabaseSummary
            {
                TotalTenders = total,
                ByLawType = byLawType,
                ByStage = byStage,
                TopRegions = topRegions,
                PriceMin = priceMin,
                PriceMax = priceMax,
                PriceMedian = priceMedian,
                ProfitabilityBuckets = profitabilityBuckets,
                CompetitionBuckets = competitionBuckets,
                TopKeywords = topKeywords,
                GeneratedAt = DateTime.UtcNow,
            };
        }

        private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "и","в","на","по","с","к","о","от","для","до","из","при","за","под","над","у","или","а","но",
            "the","of","for","and","to","in","on","at",
            "поставка","оказание","выполнение","работ","услуг","услуги","закупка","закупки",
            "no","№","рф"
        };

        private static List<string> ExtractTopKeywords(List<string> titles, int top)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var title in titles)
            {
                if (string.IsNullOrWhiteSpace(title)) continue;
                var words = title.Split(new[] { ' ', ',', '.', ';', ':', '"', '\'', '(', ')', '[', ']', '/', '\\', '-' },
                    StringSplitOptions.RemoveEmptyEntries);
                foreach (var w in words)
                {
                    var word = w.Trim().ToLowerInvariant();
                    if (word.Length < 4) continue;
                    if (StopWords.Contains(word)) continue;
                    if (!word.Any(char.IsLetter)) continue;
                    counts[word] = counts.GetValueOrDefault(word) + 1;
                }
            }
            return counts
                .OrderByDescending(kv => kv.Value)
                .Take(top)
                .Select(kv => kv.Key)
                .ToList();
        }

        public static IQueryable<Tender> ApplyFilters(IQueryable<Tender> query, ParsedSearchParams p)
        {
            if (p.Keywords.Any())
                query = query.Where(t => p.Keywords.Any(k => t.Title != null && t.Title.Contains(k)));

            if (p.LawType.Any())
                query = query.Where(t => t.LawType != null && p.LawType.Contains(t.LawType));

            if (p.Stage.Any())
                query = query.Where(t => t.Stage != null && p.Stage.Contains(t.Stage));

            if (p.RegionCodes.Any())
                query = query.Where(t => t.RegionCode != null && p.RegionCodes.Contains(t.RegionCode));

            if (p.MinProfitability.HasValue)
                query = query.Where(t => t.TenderScore != null && t.TenderScore.Profitability >= p.MinProfitability.Value);

            if (p.MaxCompetition.HasValue)
                query = query.Where(t => t.TenderScore != null && t.TenderScore.Competition <= p.MaxCompetition.Value);

            if (p.PriceFrom.HasValue)
                query = query.Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice >= p.PriceFrom.Value);

            if (p.PriceTo.HasValue)
                query = query.Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice <= p.PriceTo.Value);

            return query;
        }
    }
}
