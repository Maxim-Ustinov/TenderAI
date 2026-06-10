namespace TenderAI.Core.DTOs
{
public class ParsedSearchParams
{
    public List<string> Keywords { get; set; } = new();
    public List<string> RegionCodes { get; set; } = new();
    public List<string> Stage { get; set; } = new();
    public List<string> LawType { get; set; } = new();
    public List<string> ScoreReadiness { get; set; } = new();
    public int? MinProfitability { get; set; }
    public int? MaxCompetition { get; set; }
    public decimal? PriceFrom { get; set; }
    public decimal? PriceTo { get; set; }
    public string? Sort { get; set; }
}
}
