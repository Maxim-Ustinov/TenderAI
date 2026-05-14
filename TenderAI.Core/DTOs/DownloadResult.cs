namespace TenderAI.Core.DTOs
{
    public class DownloadResult
    {
        public string S3Key { get; set; } = string.Empty;
        public string FileHash { get; set; } = string.Empty; // SHA-256 hex
        public long FileSize { get; set; }
        public string ContentType { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string OriginalUrl { get; set; } = string.Empty;
    }
}
