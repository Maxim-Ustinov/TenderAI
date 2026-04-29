using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;

namespace TenderAI.Core.Services
{
    public class SavedService
    {
        private readonly ISavedRepository _savedRepository;
        public SavedService(ISavedRepository savedRepository)
        {
            _savedRepository = savedRepository;
        }
        public void Add(Guid userId, Guid tenderId)
        {
            bool existing = _savedRepository.Exists(userId, tenderId);
            if (existing == true) return;
            SavedTender savedTender = new SavedTender
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                TenderId = tenderId,
                CreatedAt = DateTime.UtcNow,
            };
            _savedRepository.AddTender(savedTender);
        }

        public List<SavedTender> GetByUserId(Guid userId)
        {
            var savedTender = _savedRepository.GetByUserId(userId);
            return savedTender;
        }

        public void Delete(Guid userId, Guid tenderId)
        {
            _savedRepository.Delete(userId, tenderId);
        }
    }
}