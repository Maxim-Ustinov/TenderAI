using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace TenderAI.Infrastructure.Repositories
{
    public class PersonalScoreRepository : IPersonalScoreRepository
    {
        private readonly AppDbContext _db;

        public PersonalScoreRepository(AppDbContext db)
        {
            _db = db;
        }

        public void ReplaceForProfile(Guid profileId, IEnumerable<PersonalTenderScore> scores)
        {
            using var transaction = _db.Database.BeginTransaction();
            _db.PersonalTenderScores.Where(p => p.ProfileId == profileId).ExecuteDelete();
            _db.PersonalTenderScores.AddRange(scores);
            _db.SaveChanges();
            transaction.Commit();
        }

        public PersonalTenderScore? GetByProfileAndTender(Guid profileId, Guid tenderId)
        {
            return _db.PersonalTenderScores
                .FirstOrDefault(p => p.ProfileId == profileId && p.TenderId == tenderId);
        }

        public List<PersonalTenderScore> GetByProfile(Guid profileId)
        {
            return _db.PersonalTenderScores
                .Where(p => p.ProfileId == profileId)
                .ToList();
        }
    }
}
