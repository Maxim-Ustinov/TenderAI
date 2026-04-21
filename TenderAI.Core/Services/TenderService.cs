using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using System.Text.Json;

namespace TenderAI.Core.Services
{
    public class TenderService
    {
        public readonly ITenderRepository _tenderRepository;
        public readonly ISearchRepository _searchRepository;
        public TenderService(ITenderRepository tenderRepository, ISearchRepository searchRepository)
        {
            _tenderRepository = tenderRepository;
            _searchRepository = searchRepository;
        }

        public List<Tender> GetTendersForUser(Guid userId, Guid? profileId)
        {
            var searchProfiles = profileId == null 
            ? _searchRepository.GetByUserId(userId)
            : _searchRepository.GetByUserId(userId).Where(p =>p.Id == profileId).ToList();
            var tenders = _tenderRepository.GetAll();
            var result = new List<Tender>();
            foreach (var profile in searchProfiles)
            {
                var deserializatedParams = JsonSerializer.Deserialize<ParsedSearchParams>(profile.ParsedParams, new JsonSerializerOptions {PropertyNameCaseInsensitive = true});
                if (deserializatedParams == null) continue;
                var filtered = FilterTenders(tenders, deserializatedParams);
                result.AddRange(filtered);
            }
            return result.DistinctBy(t => t.Id).ToList();
        }

        public Tender? GetById(Guid id)
        {
            return _tenderRepository.GetById(id);
        }

        public static List<Tender> FilterTenders(List<Tender> tenders, ParsedSearchParams p)
        {
            return tenders.Where(t =>
        (!p.Keywords.Any() || p.Keywords.Any(k => t.Title != null && t.Title.Contains(k))) &&
        (!p.LawType.Any() || (t.LawType != null && p.LawType.Contains(t.LawType))) &&
        (!p.Stage.Any() || (t.Stage != null && p.Stage.Contains(t.Stage))) &&
        (!p.RegionCodes.Any() || (t.RegionCode != null && p.RegionCodes.Contains(t.RegionCode))) &&
        (p.PriceFrom == null || t.Budget >= p.PriceFrom) &&
        (p.PriceTo == null || t.Budget <= p.PriceTo) &&
        (string.IsNullOrEmpty(p.MinProfitability) 
            || t.TenderScore != null && t.TenderScore.Profitability == p.MinProfitability)
    ).ToList();
        }
    }
}