using TenderAI.Core.Entities;

namespace TenderAI.Core.DTOs
{
    public class ChatActionResult
    {
        public string Reply { get; set; } = string.Empty;
        public bool ProfileUpdated { get; set; }
        public ParsedSearchParams? NewFilters { get; set; }
        public List<Tender>? Tenders { get; set; }
        public List<PersonalScoreDTO>? Scores { get; set; }
        public string? AppliedFiltersSummary { get; set; }
        public bool NoResults { get; set; }
    }
}
