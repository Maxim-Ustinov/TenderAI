namespace TenderAI.Core.Entities
{
    public class Tender
    {
    public Guid Id { get; set; }
    public string ExternalId { get; set; }    
    public string? Title { get; set; }
    public string? TenderType { get; set; } 
    public string? RegionCode { get; set; } = null;
    public string? Url { get; set; }
    public string? LawType { get; set; }    
    public string? Stage { get; set; }    
    public TenderScore? TenderScore { get; set ;}
    public DateTime? PublishedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Customer? Customer { get; set; }
    public TenderProcedure? TenderProcedure { get; set; }
    public ContractPrice? ContractPrice { get; set; }
    }
}