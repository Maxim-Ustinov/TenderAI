using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class FileParserHtmlSnapshotStore : IParserHtmlSnapshotStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly IConfiguration _config;
        private readonly ILogger<FileParserHtmlSnapshotStore> _logger;
        private readonly bool _enabled;
        private readonly string _rootPath;
        private readonly int _maxSnapshotsPerParser;
        private readonly int _maxBytesPerSnapshot;

        public FileParserHtmlSnapshotStore(
            IConfiguration config,
            ILogger<FileParserHtmlSnapshotStore> logger)
        {
            _config = config;
            _logger = logger;
            _enabled = config.GetValue<bool?>("ParserHealth:SnapshotsEnabled") ?? true;
            _rootPath = config.GetValue<string?>("ParserHealth:SnapshotRootPath")
                ?? Path.Combine(Path.GetTempPath(), "tenderai-parser-snapshots");
            _maxSnapshotsPerParser = Math.Max(0, config.GetValue<int?>("ParserHealth:MaxSnapshotsPerParser") ?? 100);
            _maxBytesPerSnapshot = Math.Max(0, config.GetValue<int?>("ParserHealth:MaxBytesPerSnapshot") ?? 5_000_000);
        }

        public async Task<string?> SaveAsync(
            string parserName,
            string sourceUrl,
            string html,
            string reason,
            IReadOnlyList<ParseIssue>? issues = null,
            CancellationToken cancellationToken = default)
        {
            if (!_enabled || _maxSnapshotsPerParser == 0 || string.IsNullOrWhiteSpace(html))
                return null;

            try
            {
                var safeParser = Sanitize(parserName);
                var dir = Path.Combine(_rootPath, safeParser);
                Directory.CreateDirectory(dir);

                var savedAt = DateTime.UtcNow;
                var urlHash = Hash(sourceUrl);
                var stem = string.Join("_",
                    savedAt.ToString("yyyyMMdd-HHmmss-fff"),
                    Sanitize(reason),
                    urlHash[..8]);

                var limitedHtml = LimitHtml(html, out var truncated, out var originalBytes);
                var htmlPath = Path.Combine(dir, stem + ".html");
                var metaPath = Path.Combine(dir, stem + ".json");

                await File.WriteAllTextAsync(htmlPath, limitedHtml, Encoding.UTF8, cancellationToken);
                await File.WriteAllTextAsync(
                    metaPath,
                    JsonSerializer.Serialize(new
                    {
                        savedAtUtc = savedAt,
                        parserName,
                        sourceUrl,
                        reason,
                        issues,
                        originalBytes,
                        savedBytes = Encoding.UTF8.GetByteCount(limitedHtml),
                        truncated
                    }, JsonOptions),
                    Encoding.UTF8,
                    cancellationToken);

                CleanupParserDirectory(dir);
                return htmlPath;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                _logger.LogWarning(e,
                    "Parser snapshots: failed to save snapshot for {ParserName} ({SourceUrl})",
                    parserName, sourceUrl);
                return null;
            }
        }

        public Task CleanupAsync(CancellationToken cancellationToken = default)
        {
            if (!_enabled || !Directory.Exists(_rootPath))
                return Task.CompletedTask;

            foreach (var dir in Directory.GetDirectories(_rootPath))
                CleanupParserDirectory(dir);

            return Task.CompletedTask;
        }

        private string LimitHtml(string html, out bool truncated, out int originalBytes)
        {
            originalBytes = Encoding.UTF8.GetByteCount(html);
            truncated = false;
            if (_maxBytesPerSnapshot == 0 || originalBytes <= _maxBytesPerSnapshot)
                return html;

            truncated = true;
            var maxChars = Math.Min(html.Length, _maxBytesPerSnapshot);
            while (maxChars > 0 && Encoding.UTF8.GetByteCount(html[..maxChars]) > _maxBytesPerSnapshot)
                maxChars = (int)(maxChars * 0.9);

            return html[..maxChars];
        }

        private void CleanupParserDirectory(string dir)
        {
            var htmlFiles = new DirectoryInfo(dir)
                .GetFiles("*.html")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(_maxSnapshotsPerParser)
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
