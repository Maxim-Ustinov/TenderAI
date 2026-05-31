using TenderAI.Core.DTOs;

namespace TenderAI.Core.Interfaces
{
    public interface IDocumentDownloader
    {
        /// <summary>
        /// Скачивает файл по URL, грузит в S3, считает SHA-256.
        /// Возвращает null если файл больше лимита, недоступен, или другая критическая проблема.
        /// </summary>
        Task<DownloadResult?> DownloadAndStoreAsync(
            string url,
            Guid tenderId,
            string fileName,
            string? contentTypeHint,
            CancellationToken ct = default);
    }
}
