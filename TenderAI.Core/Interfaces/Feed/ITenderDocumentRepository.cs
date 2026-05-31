using TenderAI.Core.Entities;

namespace TenderAI.Core.Interfaces
{
    public interface ITenderDocumentRepository
    {
        // Заменяет все документы тендера на новый список (idempotent для повторного парсинга).
        // Lifecycle привязан к тендеру — старые записи удаляются.
        Task ReplaceForTenderAsync(Guid tenderId, IEnumerable<TenderDocument> documents);

        Task<bool> HasAnyAsync(Guid tenderId);
    }
}
