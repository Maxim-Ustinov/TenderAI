using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IPersonalScoreRepository
    {
        void ReplaceForProfile(Guid profileId, IEnumerable<PersonalTenderScore> scores);
        PersonalTenderScore? GetByProfileAndTender(Guid profileId, Guid tenderId);
        List<PersonalTenderScore> GetByProfile(Guid profileId);
    }
}
