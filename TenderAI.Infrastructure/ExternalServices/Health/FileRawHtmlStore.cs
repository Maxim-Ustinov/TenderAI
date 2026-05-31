using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TenderAI.Infrastructure.ExternalServices
{
    public sealed class FileRawHtmlStore : IRawHtmlStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly ILogger<FileRawHtmlStore> _log;
        private readonly bool _enabled;
        private readonly string _rootPath;
        private readonly int _maxRecentFiles;
        private readonly int _maxLowCoverageFiles;
        private readonly int _maxBytesPerPage;

        public FileRawHtmlStore(IConfiguration config, ILogger<FileRawHtmlStore> log)
        {
            _log = log;
            // Дефолт false: на проде секции RawHtmlStorage нет (она только в
            // gitignore-нутом appsettings.Development.json) — фича-отладка не
            // должна включаться сама и писать сырой HTML в /tmp. Dev включает явно.
            _enabled = config.GetValue<bool?>("RawHtmlStorage:Enabled") ?? false;
            _rootPath = config.GetValue<string?>("RawHtmlStorage:RootPath")
                ?? Path.Combine(Path.GetTempPath(), "tenderai-raw-html");
            _maxRecentFiles = Math.Max(0, config.GetValue<int?>("RawHtmlStorage:MaxRecentFiles") ?? 200);
            _maxLowCoverageFiles = Math.Max(0, config.GetValue<int?>("RawHtmlStorage:MaxLowCoverageFiles") ?? 200);
            _maxBytesPerPage = Math.Max(0, config.GetValue<int?>("RawHtmlStorage:MaxBytesPerPage") ?? 5_000_000);
        }

        public Task SaveRecentAsync(RawHtmlSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return SaveAsync("recent", snapshot, _maxRecentFiles, cancellationToken);
        }

        public Task SaveLowCoverageAsync(RawHtmlSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            return SaveAsync("low-coverage", snapshot, _maxLowCoverageFiles, cancellationToken);
        }

        private async Task SaveAsync(
            string bucket,
            RawHtmlSnapshot snapshot,
            int maxFiles,
            CancellationToken cancellationToken)
        {
            if (!_enabled || maxFiles == 0 || string.IsNullOrWhiteSpace(snapshot.Html))
                return;

            try
            {
                var dir = Path.Combine(_rootPath, bucket);
                Directory.CreateDirectory(dir);

                var savedAt = DateTime.UtcNow;
                var urlHash = Hash(snapshot.Url);
                var tenderIdentity = snapshot.TenderId?.ToString("N");
                var identity = snapshot.ExternalId
                    ?? (tenderIdentity == null ? null : tenderIdentity[..Math.Min(12, tenderIdentity.Length)])
                    ?? urlHash[..12];
                var fileStem = string.Join("_",
                    savedAt.ToString("yyyyMMdd-HHmmss-fff"),
                    Sanitize(snapshot.Source),
                    Sanitize(identity),
                    urlHash[..8]);

                var html = LimitHtml(snapshot.Html, out var truncated, out var originalBytes);
                var htmlPath = Path.Combine(dir, fileStem + ".html");
                var metaPath = Path.Combine(dir, fileStem + ".json");

                await File.WriteAllTextAsync(htmlPath, html, Encoding.UTF8, cancellationToken);
                await File.WriteAllTextAsync(
                    metaPath,
                    JsonSerializer.Serialize(new
                    {
                        savedAtUtc = savedAt,
                        bucket,
                        snapshot.Source,
                        snapshot.Url,
                        snapshot.TenderId,
                        snapshot.ExternalId,
                        snapshot.LawType,
                        snapshot.Reason,
                        snapshot.Tags,
                        originalBytes,
                        savedBytes = Encoding.UTF8.GetByteCount(html),
                        truncated
                    }, JsonOptions),
                    Encoding.UTF8,
                    cancellationToken);

                CleanupBucket(dir, maxFiles);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                _log.LogWarning(e,
                    "RawHtmlStorage: failed to save {Bucket} snapshot for {Source} ({Url})",
                    bucket, snapshot.Source, snapshot.Url);
            }
        }

        private string LimitHtml(string html, out bool truncated, out int originalBytes)
        {
            originalBytes = Encoding.UTF8.GetByteCount(html);
            truncated = false;
            if (_maxBytesPerPage == 0 || originalBytes <= _maxBytesPerPage)
                return html;

            truncated = true;
            var maxChars = Math.Min(html.Length, _maxBytesPerPage);
            while (maxChars > 0 && Encoding.UTF8.GetByteCount(html[..maxChars]) > _maxBytesPerPage)
                maxChars = (int)(maxChars * 0.9);

            return html[..maxChars];
        }

        private static void CleanupBucket(string dir, int maxFiles)
        {
            var htmlFiles = new DirectoryInfo(dir)
                .GetFiles("*.html")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(maxFiles)
                .ToList();

            foreach (var file in htmlFiles)
            {
                TryDelete(file.FullName);
                TryDelete(Path.ChangeExtension(file.FullName, ".json"));
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // best-effort cleanup
            }
        }

        private static string Hash(string value)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        private static string Sanitize(string value)
        {
            var clean = Regex.Replace(value, @"[^a-zA-Z0-9_-]+", "-").Trim('-');
            return string.IsNullOrEmpty(clean) ? "unknown" : clean;
        }
    }
}
