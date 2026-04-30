using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public class TenderService
    {
        private readonly ILogger<TenderService> _logger;
        private readonly ITenderRepository _tenderRepository;
        private readonly ISearchRepository _searchRepository;
        private readonly ISavedRepository _savedRepository;
        public TenderService(ILogger<TenderService> logger, ITenderRepository tenderRepository, ISearchRepository searchRepository, ISavedRepository savedRepository)
        {
            _logger = logger;
            _tenderRepository = tenderRepository;
            _searchRepository = searchRepository;
            _savedRepository = savedRepository;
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

            if (p.PriceFrom.HasValue)
                query = query.Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice >= p.PriceFrom.Value);

            if (p.PriceTo.HasValue)
                query = query.Where(t => t.ContractPrice != null && t.ContractPrice.StartPrice <= p.PriceTo.Value);

            return query;
        }
    }
}