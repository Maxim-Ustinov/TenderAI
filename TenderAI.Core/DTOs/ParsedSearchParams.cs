public class ParsedSearchParams
{
    public List<string> Keywords { get; set; }
    public List<string> RegionCodes { get; set; }
    public List<string> Stage { get; set; }
    public List<string> LawType { get; set; }
    public decimal? PriceFrom { get; set; }
    public decimal? PriceTo { get; set; }
}