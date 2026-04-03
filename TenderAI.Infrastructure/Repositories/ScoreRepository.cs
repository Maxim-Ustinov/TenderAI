using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Repositories
{
public class ScoreRepository : IScoreRepository
{
    private readonly AppDbContext _db;
    public ScoreRepository(AppDbContext db)
    {
        _db = db;
    }
    public void Add(TenderScore score)
    {
        _db.TenderScores.Add(score);
        _db.SaveChanges();
    }
    
    public TenderScore? GetByTenderId(Guid tenderId)
    {
        return _db.TenderScores.FirstOrDefault(ts => ts.TenderId == tenderId);
    }
}
}