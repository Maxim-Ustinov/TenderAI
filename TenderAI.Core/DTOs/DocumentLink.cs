namespace TenderAI.Core.DTOs
{
    public class DocumentLink
    {
        public string Url { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string? Description { get; set; }  // человекочитаемое описание (актуально для 44-ФЗ)
        public string? Section { get; set; }      // "Извещение о закупке" / "Протоколы работы комиссии"
        public string? ContentType { get; set; }  // вычисляется из расширения файла
    }
}
