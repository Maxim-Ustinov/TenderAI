namespace TenderAI.Core.DTOs
{
    // Форма "newFilters", которую возвращает GPT в чате.
    // Отличается от ParsedSearchParams одним полем: регионы здесь — НАЗВАНИЯ
    // (Regions), а не коды ОКАТО. GPT надёжно знает названия регионов, но
    // галлюцинирует числовые коды. ChatReply переводит Regions → RegionCodes
    // детерминированно через RegionMap.ResolveCode.
    public class GptChatFilters
    {
        public List<string>? Keywords { get; set; }
        public List<string>? Regions { get; set; }
        public List<string>? Stage { get; set; }
        public List<string>? LawType { get; set; }
        public List<string>? ScoreReadiness { get; set; }
        public int? MinProfitability { get; set; }
        public int? MaxCompetition { get; set; }
        public decimal? PriceFrom { get; set; }
        public decimal? PriceTo { get; set; }
        public string? Sort { get; set; }
    }
}
