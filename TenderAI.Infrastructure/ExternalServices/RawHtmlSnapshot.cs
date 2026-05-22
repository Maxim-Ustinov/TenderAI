namespace TenderAI.Infrastructure.ExternalServices
{
    public sealed record RawHtmlSnapshot(
        string Source,
        string Url,
        string Html,
        Guid? TenderId = null,
        string? ExternalId = null,
        string? LawType = null,
        string? Reason = null,
        IReadOnlyDictionary<string, string?>? Tags = null);
}
