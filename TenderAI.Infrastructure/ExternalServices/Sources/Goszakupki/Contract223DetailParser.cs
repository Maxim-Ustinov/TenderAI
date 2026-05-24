using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер детальных страниц договора 223-ФЗ.
    //
    // Две страницы:
    //   - contract-info.html?id=N — общая инфо (способ закупки, даты, ИКЗ)
    //   - contract-subject.html?id=N — предмет договора (ОКПД, объекты закупки)
    //
    // **Лояльность парсера:** 223-ФЗ часто не содержит SupplierInn и TenderRegNumber
    // (закон не обязывает раскрывать поставщика, "иной способ закупки" не имеет
    // извещения). Это **не Structural failure** — парсер возвращает Success=true
    // даже когда ничего интересного не нашёл, лишь подтвердил HTTP 200 OK.
    //
    // Селекторы: смесь `section__title`/`section__info` (для большинства полей)
    // + явные поиски ссылок на тендер.
    public class Contract223DetailParser
    {
        public const string ParserNameContract = "Goszakupki.Contract223DetailParser.ContractInfo";
        public const string ParserNameSubject = "Goszakupki.Contract223DetailParser.ContractSubject";

        public static string BuildContractInfoUrl(string sourceInternalId)
            => $"https://zakupki.gov.ru/epz/contractfz223/card/contract-info.html?id={Uri.EscapeDataString(sourceInternalId)}";

        public static string BuildContractSubjectUrl(string sourceInternalId)
            => $"https://zakupki.gov.ru/epz/contractfz223/card/contract-subject.html?id={Uri.EscapeDataString(sourceInternalId)}";

        public ParseResult<ContractDetail223> ParseContractInfo(string html, string sourceUrl)
        {
            var result = new ParseResult<ContractDetail223>
            {
                ParserName = ParserNameContract,
                SourceUrl = sourceUrl,
                Item = new ContractDetail223()
            };

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            // Чувствительная sanity-проверка: блок с заказчиком должен быть.
            // Если его нет — DOM реально сломан.
            var anchorPresent = doc.DocumentNode.SelectSingleNode(
                "//h2[contains(@class, 'blockInfo__title')]") != null;
            if (!anchorPresent)
            {
                result.Success = false;
                result.FailureCategory = ParseFailureCategory.Structural;
                result.AddIssue(
                    "Contract 223 detail page has no blockInfo sections — DOM changed",
                    severity: ParseIssueSeverity.Error,
                    selectorXPath: "//h2[contains(@class, 'blockInfo__title')]");
                return result;
            }

            result.Item.ProcurementMethod = ExtractValue(doc, "Способ закупки");
            result.MarkField("ProcurementMethod", !string.IsNullOrWhiteSpace(result.Item.ProcurementMethod));

            result.Item.TenderRegNumber = ExtractTenderRegNumber(doc);
            result.MarkField("TenderRegNumber", !string.IsNullOrWhiteSpace(result.Item.TenderRegNumber));

            result.Item.ExecutionStartAt = ParseDate(ExtractValue(doc,
                "Дата начала исполнения договора",
                "Дата начала исполнения"));
            result.MarkField("ExecutionStartAt", result.Item.ExecutionStartAt.HasValue);

            result.Item.ExecutionEndAt = ParseDate(ExtractValue(doc,
                "Дата окончания исполнения договора",
                "Дата окончания исполнения"));
            result.MarkField("ExecutionEndAt", result.Item.ExecutionEndAt.HasValue);

            result.Item.IsSmp = DetectSmp(doc);
            result.MarkField("IsSmp", result.Item.IsSmp);

            // SupplierInn для 223-ФЗ — часто null, это нормально. Не падаем.
            result.Success = true;
            return result;
        }

        public ParseResult<ContractSubject223> ParseContractSubject(string html, string sourceUrl)
        {
            var result = new ParseResult<ContractSubject223>
            {
                ParserName = ParserNameSubject,
                SourceUrl = sourceUrl,
                Item = new ContractSubject223()
            };

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var (code, name) = ExtractFirstOkpd(doc);
            result.Item.OkpdCode = code;
            result.Item.OkpdName = name;
            result.MarkField("OkpdCode", !string.IsNullOrWhiteSpace(code));
            result.MarkField("OkpdName", !string.IsNullOrWhiteSpace(name));

            // Для 223 ОКПД может отсутствовать (например, услуги без классификатора).
            // Не Structural failure, просто Warning в health-monitor.
            result.Success = true;
            if (string.IsNullOrWhiteSpace(code))
            {
                result.AddIssue(
                    "ОКПД2 code not found in contract-subject (часто допустимо для 223-ФЗ)",
                    field: "OkpdCode",
                    severity: ParseIssueSeverity.Warning,
                    selectorXPath: "//th[contains(., 'ОКПД2')]/ancestor::table[1]//tbody/tr[1]/td");
            }
            return result;
        }

        private static string? ExtractTenderRegNumber(HtmlDocument doc)
        {
            // 223 часто заключает без извещения. Если ссылка есть — она ведёт на
            // /epz/order/notice/... (44-ФЗ совместная закупка) или /epz/223/purchase/...
            var link = doc.DocumentNode.SelectSingleNode(
                "//a[contains(@href, 'regNumber=') or contains(@href, 'noticeNumber=')]");
            if (link == null) return null;

            var href = link.GetAttributeValue("href", "");
            var match = Regex.Match(href, @"(?:regNumber|noticeNumber)=([0-9]{15,25})");
            return match.Success ? match.Groups[1].Value : null;
        }

        private static (string? code, string? name) ExtractFirstOkpd(HtmlDocument doc)
        {
            // <th>ОКПД2</th> ... <td>{code}<br>{name}</td>
            var thNodes = doc.DocumentNode.SelectNodes("//th");
            if (thNodes == null) return (null, null);

            foreach (var th in thNodes)
            {
                if (!CleanText(th.InnerText).Contains("ОКПД2", StringComparison.OrdinalIgnoreCase))
                    continue;

                // Найти позицию th внутри строки заголовка, чтобы взять td с тем же индексом.
                var headerRow = th.AncestorsAndSelf().FirstOrDefault(n => n.Name == "tr");
                if (headerRow == null) continue;

                var headerCells = headerRow.SelectNodes(".//th");
                if (headerCells == null) continue;
                var colIndex = headerCells.IndexOf(th);
                if (colIndex < 0) continue;

                var table = th.AncestorsAndSelf().FirstOrDefault(n => n.Name == "table");
                var dataRow = table?.SelectSingleNode(".//tbody/tr[1]") ??
                              table?.SelectSingleNode(".//tr[not(.//th)][1]");
                if (dataRow == null) continue;

                var cells = dataRow.SelectNodes("./td");
                if (cells == null || colIndex >= cells.Count) continue;

                var cellText = CleanText(cells[colIndex].InnerText);
                var codeMatch = Regex.Match(cellText, @"\b\d{2}\.\d{2}\.\d{2}\.\d{2,3}\b");
                if (!codeMatch.Success) continue;

                var code = codeMatch.Value;
                var nameRaw = cellText[(codeMatch.Index + codeMatch.Length)..].Trim();
                return (code, string.IsNullOrWhiteSpace(nameRaw) ? null : ShortenName(nameRaw));
            }

            // Fallback: первый код с правильным форматом в тексте.
            var any = Regex.Match(doc.DocumentNode.InnerText, @"\b\d{2}\.\d{2}\.\d{2}\.\d{2,3}\b");
            return (any.Success ? any.Value : null, null);
        }

        private static string? ShortenName(string raw)
        {
            var oneLine = Regex.Replace(raw, @"\s+", " ").Trim();
            if (oneLine.Length <= 200) return oneLine;
            var dot = oneLine.IndexOf('.', 50);
            return dot > 0 ? oneLine[..dot].Trim() : oneLine[..200];
        }

        private static bool DetectSmp(HtmlDocument doc)
        {
            var fullText = CleanText(doc.DocumentNode.InnerText);
            return Regex.IsMatch(fullText, @"\bСМП\b")
                || fullText.Contains("малого предпринимательства", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ExtractValue(HtmlDocument doc, params string[] labels)
        {
            var titles = doc.DocumentNode.SelectNodes(
                "//span[contains(@class, 'section__title')]");
            if (titles == null) return null;

            foreach (var label in labels)
            {
                var normalized = Normalize(label);
                foreach (var t in titles)
                {
                    if (!Normalize(CleanText(t.InnerText)).StartsWith(normalized,
                        StringComparison.OrdinalIgnoreCase))
                        continue;
                    var info = t.SelectSingleNode(
                        "following-sibling::span[contains(@class, 'section__info')][1]");
                    var v = info == null ? null : CleanText(info.InnerText);
                    if (!string.IsNullOrWhiteSpace(v)) return v;
                }
            }
            return null;
        }

        private static DateTime? ParseDate(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var m = Regex.Match(raw, @"\b(\d{2}\.\d{2}\.\d{4})\b");
            if (!m.Success) return null;
            return DateTime.TryParseExact(m.Groups[1].Value, "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var d) ? d : null;
        }

        private static string CleanText(string raw)
            => Regex.Replace(HtmlEntity.DeEntitize(raw).Replace(' ', ' ').Trim(), @"\s+", " ");

        private static string Normalize(string raw)
            => CleanText(raw).Replace("ё", "е", StringComparison.OrdinalIgnoreCase);
    }

    public class ContractDetail223
    {
        public string? TenderRegNumber { get; set; }
        public string? ProcurementMethod { get; set; }
        public DateTime? ExecutionStartAt { get; set; }
        public DateTime? ExecutionEndAt { get; set; }
        public bool IsSmp { get; set; }
    }

    public class ContractSubject223
    {
        public string? OkpdCode { get; set; }
        public string? OkpdName { get; set; }
    }
}
