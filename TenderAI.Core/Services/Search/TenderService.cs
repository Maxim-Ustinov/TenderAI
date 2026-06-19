using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using System.Text.Json;
using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using TenderAI.Core.Constants;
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

        public PagedResult<Tender> GetTendersForUser(
            Guid userId,
            Guid profileId,
            int page = 1,
            int pageSize = 20,
            TenderFeedSort sort = TenderFeedSort.Newest)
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

            var filtered = ApplyFilters(_tenderRepository.QueryFeed(), parsed);

            var total = filtered.Count();

            // Сортировка в три ключа:
            // (1) PublishedAt DESC — свежие публикации сверху;
            // (2) CreatedAt DESC — PublishedAt с ЕИС только дата (полночь), поэтому
            //     внутри одного дня только что добавленные тендеры поднимаются наверх,
            //     а не тонут в произвольном порядке строк;
            // (3) Id DESC — уникальный финальный тай-брейкер: PublishedAt+CreatedAt не
            //     уникальны (бэкфилл-строки делят время миграции), а без уникального
            //     ключа PostgreSQL не гарантирует стабильный порядок «ничьих» между
            //     страницами → один тендер дублировался на соседних страницах при скролле.
            var items = ApplySort(filtered, sort)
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

            var scoreReadiness = new Dictionary<string, int>
            {
                ["none"] = q.Count(t => t.TenderScore == null
                    || (t.TenderScore.TenderOnlyOverallScore == null
                        && t.TenderScore.CustomerAwareOverallScore == null
                        && t.TenderScore.OverallScore == null)),
                ["preliminary"] = q.Count(t => t.TenderScore != null
                    && t.TenderScore.DeepStatus != "done"
                    && t.TenderScore.CustomerAwareOverallScore == null
                    && (t.TenderScore.TenderOnlyOverallScore != null
                        || (t.TenderScore.DeepStatus == "preliminary" && t.TenderScore.OverallScore != null))),
                ["complete"] = q.Count(t => t.TenderScore != null
                    && (t.TenderScore.CustomerAwareOverallScore != null
                        || (t.TenderScore.DeepStatus == "done" && t.TenderScore.OverallScore != null))),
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
                ScoreReadiness = scoreReadiness,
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
                query = query.Where(BuildRegionPredicate(p.RegionCodes));

            if (p.MinProfitability.HasValue)
                query = query.Where(t => t.TenderScore != null && t.TenderScore.Profitability >= p.MinProfitability.Value);

            if (p.MaxCompetition.HasValue)
                query = query.Where(t => t.TenderScore != null && t.TenderScore.Competition <= p.MaxCompetition.Value);

            var scoreReadiness = NormalizeScoreReadiness(p.ScoreReadiness);
            if (scoreReadiness.Count > 0)
            {
                var includeNone = scoreReadiness.Contains("none");
                var includePreliminary = scoreReadiness.Contains("preliminary");
                var includeComplete = scoreReadiness.Contains("complete");

                query = query.Where(t =>
                    (includeNone
                        && (t.TenderScore == null
                            || (t.TenderScore.TenderOnlyOverallScore == null
                                && t.TenderScore.CustomerAwareOverallScore == null
                                && t.TenderScore.OverallScore == null)))
                    || (includePreliminary
                        && t.TenderScore != null
                        && t.TenderScore.DeepStatus != "done"
                        && t.TenderScore.CustomerAwareOverallScore == null
                        && (t.TenderScore.TenderOnlyOverallScore != null
                            || (t.TenderScore.DeepStatus == "preliminary" && t.TenderScore.OverallScore != null)))
                    || (includeComplete
                        && t.TenderScore != null
                        && (t.TenderScore.CustomerAwareOverallScore != null
                            || (t.TenderScore.DeepStatus == "done" && t.TenderScore.OverallScore != null))));
            }

            if (p.PriceFrom.HasValue)
                query = query.Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice >= p.PriceFrom.Value);

            if (p.PriceTo.HasValue)
                query = query.Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice <= p.PriceTo.Value);

            return query;
        }

        private static HashSet<string> NormalizeScoreReadiness(IEnumerable<string>? values)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in values ?? Enumerable.Empty<string>())
            {
                var value = raw.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "");
                switch (value)
                {
                    case "none":
                    case "noscore":
                    case "unscored":
                        result.Add("none");
                        break;
                    case "preliminary":
                    case "prelim":
                    case "partial":
                        result.Add("preliminary");
                        break;
                    case "complete":
                    case "full":
                    case "final":
                    case "done":
                        result.Add("complete");
                        break;
                }
            }
            return result;
        }

        public static IOrderedQueryable<Tender> ApplySort(IQueryable<Tender> query, TenderFeedSort sort)
        {
            return sort switch
            {
                TenderFeedSort.PriceAsc => ThenByNewest(query
                    .OrderBy(t => t.ContractPrice == null || t.ContractPrice.StartPrice == null)
                    .ThenBy(t => t.ContractPrice == null ? null : t.ContractPrice.StartPrice)),

                TenderFeedSort.PriceDesc => ThenByNewest(query
                    .OrderBy(t => t.ContractPrice == null || t.ContractPrice.StartPrice == null)
                    .ThenByDescending(t => t.ContractPrice == null ? null : t.ContractPrice.StartPrice)),

                TenderFeedSort.DeadlineAsc => ThenByNewest(query
                    .OrderBy(t => t.TenderProcedure == null || t.TenderProcedure.ApplicationDeadline == null)
                    .ThenBy(t => t.TenderProcedure == null ? null : t.TenderProcedure.ApplicationDeadline)),

                TenderFeedSort.DeadlineDesc => ThenByNewest(query
                    .OrderBy(t => t.TenderProcedure == null || t.TenderProcedure.ApplicationDeadline == null)
                    .ThenByDescending(t => t.TenderProcedure == null ? null : t.TenderProcedure.ApplicationDeadline)),

                // Ранжируем только тендеры с РЕАЛЬНЫМ free-score (DeepStatus preliminary/done).
                // У skipped/failed/pending остаётся placeholder Profitability/Competition
                // (старый scoring = 70) — их вниз, как и тендеры без score: иначе они всплывают
                // наверх с «— БАЛЛ» на фронте (там hasAnalysis = preliminary/done).
                TenderFeedSort.ProfitabilityDesc => ThenByNewest(query
                    .OrderBy(t => t.TenderScore == null
                        || (t.TenderScore.DeepStatus != "preliminary" && t.TenderScore.DeepStatus != "done"))
                    .ThenByDescending(t => t.TenderScore == null ? null : (int?)t.TenderScore.Profitability)),

                TenderFeedSort.CompetitionAsc => ThenByNewest(query
                    .OrderBy(t => t.TenderScore == null
                        || (t.TenderScore.DeepStatus != "preliminary" && t.TenderScore.DeepStatus != "done"))
                    .ThenBy(t => t.TenderScore == null ? null : (int?)t.TenderScore.Competition)),

                _ => OrderByNewest(query)
            };
        }

        private static IOrderedQueryable<Tender> OrderByNewest(IQueryable<Tender> query)
        {
            return query
                .OrderBy(t => t.PublishedAt == null)
                .ThenByDescending(t => t.PublishedAt)
                .ThenByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id);
        }

        private static IOrderedQueryable<Tender> ThenByNewest(IOrderedQueryable<Tender> query)
        {
            return query
                .ThenBy(t => t.PublishedAt == null)
                .ThenByDescending(t => t.PublishedAt)
                .ThenByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id);
        }

        private static Expression<Func<Tender, bool>> BuildRegionPredicate(IEnumerable<string> regionCodes)
        {
            var codes = regionCodes
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => RegionMap.ResolveCode(c) ?? c)
                .Distinct()
                .ToList();

            var terms = RegionMap.GetFilterTerms(codes)
                .Select(t => t.ToLowerInvariant())
                .Distinct()
                .ToList();

            Expression<Func<Tender, bool>> predicate = t => false;

            foreach (var code in codes)
            {
                var c = code;
                predicate = OrElse(predicate, t => t.RegionCode == c);
            }

            foreach (var term in terms)
            {
                var q = term;
                predicate = OrElse(predicate, t =>
                    (t.Customer != null && t.Customer.Region != null && t.Customer.Region.ToLower().Contains(q))
                    || (t.Title != null && t.Title.ToLower().Contains(q))
                    || (t.Customer != null && t.Customer.Organization != null && t.Customer.Organization.ToLower().Contains(q))
                    || (t.Customer != null && t.Customer.Location != null && t.Customer.Location.ToLower().Contains(q))
                    || (t.Customer != null && t.Customer.PostalAddress != null && t.Customer.PostalAddress.ToLower().Contains(q))
                    || (t.ContractConditions != null && t.ContractConditions.DeliveryPlace != null && t.ContractConditions.DeliveryPlace.ToLower().Contains(q))
                    || (t.TenderProcedure != null && t.TenderProcedure.ResultsLocation != null && t.TenderProcedure.ResultsLocation.ToLower().Contains(q)));
            }

            return predicate;
        }

        private static Expression<Func<T, bool>> OrElse<T>(
            Expression<Func<T, bool>> left,
            Expression<Func<T, bool>> right)
        {
            var parameter = left.Parameters[0];
            var rightBody = new ReplaceParameterVisitor(right.Parameters[0], parameter)
                .Visit(right.Body)!;
            return Expression.Lambda<Func<T, bool>>(
                Expression.OrElse(left.Body, rightBody),
                parameter);
        }

        private sealed class ReplaceParameterVisitor : ExpressionVisitor
        {
            private readonly ParameterExpression _from;
            private readonly ParameterExpression _to;

            public ReplaceParameterVisitor(ParameterExpression from, ParameterExpression to)
            {
                _from = from;
                _to = to;
            }

            protected override Expression VisitParameter(ParameterExpression node) =>
                node == _from ? _to : node;
        }
    }
}
