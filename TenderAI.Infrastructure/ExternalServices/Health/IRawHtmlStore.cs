namespace TenderAI.Infrastructure.ExternalServices
{
    public interface IRawHtmlStore
    {
        Task SaveRecentAsync(RawHtmlSnapshot snapshot, CancellationToken cancellationToken = default);

        Task SaveLowCoverageAsync(RawHtmlSnapshot snapshot, CancellationToken cancellationToken = default);
    }
}
