using TenderAI.Core.Entities;

public interface ITenderRepository
{
    public Tender? GetById(Guid id);

    public IQueryable<Tender> Query();

    public IQueryable<Tender> QueryFeed();
}