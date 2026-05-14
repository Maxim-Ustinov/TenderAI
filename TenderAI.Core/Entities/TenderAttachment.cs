namespace TenderAI.Core.Entities
{
    public class TenderAttachment
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }

        public string FileName { get; set; } = string.Empty;
        public string OriginalUrl { get; set; } = string.Empty;
        public string? S3Key { get; set; }       // null после физического удаления из S3
        public string FileHash { get; set; } = string.Empty; // SHA-256 в hex
        public long FileSize { get; set; }
        public string ContentType { get; set; } = string.Empty;

        public DateTime DownloadedAt { get; set; }
        public DateTime? DeletedAt { get; set; } // soft delete после анализа
    }
}
