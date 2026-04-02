using TenderAI.Core.Entities;

public interface IAlertRepository
{
    bool Exists(Guid userId, Guid tenderId);
    void Add(Alert alert);
}