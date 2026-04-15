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
                var deserializatedParams = JsonSerializer.Deserialize<ParsedSearchParams>(profile.ParsedParams);
                var filtered = tenders.Where(t =>
            (!deserializatedParams.Keywords.Any() || deserializatedParams.Keywords.Any(k => t.Title != null && t.Title.Contains(k))) &&
            (!deserializatedParams.LawType.Any() || (t.LawType != null && deserializatedParams.LawType.Contains(t.LawType))) &&
            (!deserializatedParams.Stage.Any() || (t.Stage != null && deserializatedParams.Stage.Contains(t.Stage))) &&
            (!deserializatedParams.RegionCodes.Any() || (t.RegionCode != null && deserializatedParams.RegionCodes.Contains(t.RegionCode))) &&
            (deserializatedParams.PriceFrom == null || t.Budget >= deserializatedParams.PriceFrom) &&
            (deserializatedParams.PriceTo == null || t.Budget <= deserializatedParams.PriceTo) &&
            (string.IsNullOrEmpty(deserializatedParams.MinProfitability) || t.TenderScore != null && t.TenderScore.Profitability == deserializatedParams.MinProfitability)
            ).ToList();
                result.AddRange(filtered);
            }
            return result.DistinctBy(t => t.Id).ToList();
        }
    }
}