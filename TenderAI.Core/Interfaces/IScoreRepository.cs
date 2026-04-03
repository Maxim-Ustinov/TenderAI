using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface IScoreRepository
    {
        void Add(TenderScore score);
        TenderScore? GetByTenderId(Guid tenderId);
    }
}