using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class DocumentDownloader : IDocumentDownloader
    {
        private readonly HttpClient _http;
        private readonly IAttachmentStorage _storage;
        private readonly ILogger<DocumentDownloader> _log;
        private readonly long _maxFileSizeBytes;

        public DocumentDownloader(
            HttpClient http,
            IAttachmentStorage storage,
            IConfiguration config,
            ILogger<DocumentDownloader> log)
        {
            _http = http;
            _storage = storage;
            _log = log;
            _maxFileSizeBytes = config.GetValue<long?>("DeepAnalysis:MaxFileSizeBytes") ?? 52_428_800; // 50 MB
        }

        public async Task<DownloadResult?> DownloadAndStoreAsync(
            string url,
            Guid tenderId,
            string fileName,
            string? contentTypeHint,
            CancellationToken ct = default)
        {
            string? tmpPath = null;
            try
            {
                using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    _log.LogWarning("Download failed: {Url} → HTTP {Status}", url, (int)resp.StatusCode);
                    return null;
                }

                // Если сервер сообщил размер — отсекаем превышение заранее
                if (resp.Content.Headers.ContentLength is long contentLen && contentLen > _maxFileSizeBytes)
                {
                    _log.LogWarning("File too large: {Url} ({Size} bytes > {Limit})", url, contentLen, _maxFileSizeBytes);
                    return null;
                }

                tmpPath = Path.Combine(Path.GetTempPath(), $"tenderai-dl-{Guid.NewGuid():N}.bin");

                long bytesWritten;
                string hashHex;
                using (var net = await resp.Content.ReadAsStreamAsync(ct))
                using (var file = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buf = new byte[81920];
                    bytesWritten = 0;
                    int n;
                    while ((n = await net.ReadAsync(buf.AsMemory(0, buf.Length), ct)) > 0)
                    {
                        bytesWritten += n;
                        if (bytesWritten > _maxFileSizeBytes)
                        {
                            _log.LogWarning("File exceeded limit during streaming: {Url}", url);
                            return null;
                        }
                        await file.WriteAsync(buf.AsMemory(0, n), ct);
                        hasher.AppendData(buf, 0, n);
                    }
                    hashHex = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
                }

                var contentType = contentTypeHint
                    ?? resp.Content.Headers.ContentType?.MediaType
                    ?? "application/octet-stream";

                var safeName = SanitizeFileName(fileName);
                var s3Key = $"tenders/{tenderId:N}/{Guid.NewGuid():N}-{safeName}";

                using (var upload = new FileStream(tmpPath, FileMode.Open, FileAccess.Read))
                    await _storage.UploadAsync(upload, s3Key, contentType, ct);

                return new DownloadResult
                {
                    S3Key = s3Key,
                    FileHash = hashHex,
                    FileSize = bytesWritten,
                    ContentType = contentType,
                    FileName = fileName,
                    OriginalUrl = url
                };
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Download/store failed for {Url}", url);
                return null;
            }
            finally
            {
                if (tmpPath != null && File.Exists(tmpPath))
                {
                    try { File.Delete(tmpPath); } catch { /* swallow */ }
                }
            }
        }

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var clean = string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
            // Длинные имена обрезаем — S3 key не любит >1024
            return clean.Length > 100 ? clean[..100] : clean;
        }
    }
}
