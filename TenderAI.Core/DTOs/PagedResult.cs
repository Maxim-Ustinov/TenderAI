using TenderAI.Core.Entities;
namespace TenderAI.Core.DTOs
{
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
}
}