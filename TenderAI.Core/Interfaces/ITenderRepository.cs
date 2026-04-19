using TenderAI.Core.Entities;

public interface ITenderRepository
{
    public List<Tender> GetAll();
    public Tender? GetById(Guid id);
}