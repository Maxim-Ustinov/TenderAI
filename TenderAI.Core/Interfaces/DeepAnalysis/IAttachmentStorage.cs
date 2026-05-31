namespace TenderAI.Core.Interfaces
{
    public interface IAttachmentStorage
    {
        Task<string> UploadAsync(Stream content, string key, string contentType, CancellationToken ct = default);
        Task<Stream> DownloadAsync(string key, CancellationToken ct = default);
        Task DeleteAsync(string key, CancellationToken ct = default);
        Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    }
}
