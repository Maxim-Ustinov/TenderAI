namespace TenderAI.Core.DTOs
{
    public class TextExtractionResult
    {
        public string Text { get; set; } = string.Empty;
        public int PageCount { get; set; }    // для PDF; для DOCX = 0
        public bool OcrNeeded { get; set; }   // PDF без текстового слоя
        public bool Skipped { get; set; }     // тип файла не поддержан
        public string? SkipReason { get; set; }
    }
}
