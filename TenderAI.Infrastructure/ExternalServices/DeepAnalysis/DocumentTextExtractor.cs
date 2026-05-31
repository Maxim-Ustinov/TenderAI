using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;
using UglyToad.PdfPig;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class DocumentTextExtractor : IDocumentTextExtractor
    {
        private readonly ILogger<DocumentTextExtractor> _log;
        private readonly int _maxPdfPages;

        public DocumentTextExtractor(IConfiguration config, ILogger<DocumentTextExtractor> log)
        {
            _log = log;
            _maxPdfPages = config.GetValue<int?>("DeepAnalysis:MaxPdfPages") ?? 100;
        }

        public TextExtractionResult Extract(byte[] content, string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            try
            {
                return ext switch
                {
                    ".pdf" => ExtractPdf(content),
                    ".docx" => ExtractDocx(content),
                    ".xlsx" => ExtractXlsx(content),
                    _ => new TextExtractionResult { Skipped = true, SkipReason = $"unsupported extension: {ext}" }
                };
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Text extraction failed for {FileName}", fileName);
                return new TextExtractionResult { Skipped = true, SkipReason = $"extraction error: {ex.GetType().Name}" };
            }
        }

        private TextExtractionResult ExtractPdf(byte[] content)
        {
            using var pdf = PdfDocument.Open(content);
            var pageCount = pdf.NumberOfPages;
            var pagesToRead = Math.Min(pageCount, _maxPdfPages);

            var sb = new StringBuilder();
            for (int i = 1; i <= pagesToRead; i++)
            {
                var page = pdf.GetPage(i);
                sb.AppendLine(page.Text);
            }

            var text = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                // PDF без текстового слоя (скан) — нужен OCR, которого пока нет
                return new TextExtractionResult { PageCount = pageCount, OcrNeeded = true };
            }
            return new TextExtractionResult { Text = text, PageCount = pageCount };
        }

        private static TextExtractionResult ExtractDocx(byte[] content)
        {
            // OpenXml требует seekable stream
            using var ms = new MemoryStream(content);
            using var doc = WordprocessingDocument.Open(ms, false);
            var body = doc.MainDocumentPart?.Document?.Body;
            if (body == null) return new TextExtractionResult { Skipped = true, SkipReason = "docx: empty body" };

            var sb = new StringBuilder();
            foreach (var para in body.Descendants<Paragraph>())
            {
                var text = para.InnerText;
                if (!string.IsNullOrWhiteSpace(text))
                    sb.AppendLine(text);
            }
            return new TextExtractionResult { Text = sb.ToString().Trim() };
        }

        private static TextExtractionResult ExtractXlsx(byte[] content)
        {
            using var ms = new MemoryStream(content);
            using var doc = SpreadsheetDocument.Open(ms, false);
            var wbPart = doc.WorkbookPart;
            if (wbPart?.Workbook == null)
                return new TextExtractionResult { Skipped = true, SkipReason = "xlsx: empty workbook" };

            // Резолвим SharedStrings один раз — большинство текстовых ячеек ссылаются на эту таблицу
            var sharedStrings = wbPart.SharedStringTablePart?.SharedStringTable
                ?.Elements<SharedStringItem>()
                .Select(s => s.InnerText)
                .ToArray() ?? [];

            var sb = new StringBuilder();
            foreach (var sheet in wbPart.Workbook.Descendants<Sheet>())
            {
                var sheetId = sheet.Id?.Value;
                if (sheetId == null) continue;
                if (wbPart.GetPartById(sheetId) is not WorksheetPart wsPart) continue;

                var sheetData = wsPart.Worksheet.GetFirstChild<SheetData>();
                if (sheetData == null) continue;

                sb.AppendLine($"[Лист: {sheet.Name}]");
                foreach (var row in sheetData.Elements<Row>())
                {
                    var cells = row.Elements<Cell>().Select(c => GetCellText(c, sharedStrings));
                    var line = string.Join("\t", cells).TrimEnd();
                    if (!string.IsNullOrWhiteSpace(line))
                        sb.AppendLine(line);
                }
                sb.AppendLine();
            }
            return new TextExtractionResult { Text = sb.ToString().Trim() };
        }

        private static string GetCellText(Cell cell, string[] sharedStrings)
        {
            var raw = cell.CellValue?.Text ?? cell.InnerText;
            if (cell.DataType?.Value == CellValues.SharedString
                && int.TryParse(raw, out var idx)
                && idx >= 0 && idx < sharedStrings.Length)
            {
                return sharedStrings[idx];
            }
            return raw;
        }
    }
}
