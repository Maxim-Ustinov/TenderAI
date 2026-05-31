using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
public class AlertRepository : IAlertRepository
{
    private readonly AppDbContext _db;
    public AlertRepository(AppDbContext db)
    {
        _db = db;
    }
    public bool Exists(Guid userId, Guid tenderId)
    {
        return _db.Alerts.Any(t => t.UserId == userId && t.TenderId == tenderId);
    }
    public void Add(Alert alert)
    {
        _db.Alerts.Add(alert);
        _db.SaveChanges();
    }
}
}