using TenderAI.Core.DTOs;

namespace TenderAI.Infrastructure.ExternalServices
{
    public interface IParserHtmlSnapshotStore
    {
        Task<string?> SaveAsync(
            string parserName,
            string sourceUrl,
            string html,
            string reason,
            IReadOnlyList<ParseIssue>? issues = null,
            CancellationToken cancellationToken = default);

        Task CleanupAsync(CancellationToken cancellationToken = default);
    }
}
