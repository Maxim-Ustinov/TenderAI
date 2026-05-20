namespace TenderAI.Core.Entities
{
    // Документ закупки, прикреплённый к тендеру на zakupki.gov.ru
    // (всё что юзер видит во вкладке "Документы" тендера).
    //
    // Отличие от TenderAttachment:
    //   TenderDocument   — листинг для отображения юзеру в UI (имя, URL, секция).
    //                      Заполняется DocumentLinksParseJob, в S3 не качаем.
    //   TenderAttachment — конкретно скачанные файлы для DeepAnalysis
    //                      (с FileHash, S3Key, FileSize). Заполняется DeepAnalysisJob.
    //
    // Концепты разделены, чтобы не делать одну толстую сущность "и для UI, и для AI".
    public class TenderDocument
    {
        public Guid Id { get; set; }
        public Guid TenderId { get; set; }
        public Tender? Tender { get; set; }

        public string FileName { get; set; } = string.Empty;
        public string OriginalUrl { get; set; } = string.Empty;
        public string? ContentType { get; set; }
        public string? Section { get; set; }        // "Извещение о закупке" / "Документация" / ...
        public string? Description { get; set; }    // человекочитаемое описание (44-ФЗ)
        public DateTime FetchedAt { get; set; }
    }
}
