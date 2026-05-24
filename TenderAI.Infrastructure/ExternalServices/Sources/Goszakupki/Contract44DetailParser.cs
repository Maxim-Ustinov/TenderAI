using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер детальных страниц контракта 44-ФЗ. Дополняет лёгкие Contract из
    // Блока 3.1 полями, которых нет на странице поиска (SupplierInn,
    // SupplierName, TenderRegNumber, OkpdCode, точные ExecutionStart/End).
    //
    // Две независимые страницы:
    //   - common-info.html?reestrNumber=N — основное (поставщик, способ закупки)
    //   - payment-info-and-target-of-order.html?reestrNumber=N — объекты закупки (ОКПД)
    //
    // Селекторы 44-ФЗ совпадают с GoszakupkiParser.EnrichFrom44
    // (`section__title`/`section__info`/`blockInfo__*`). Парсер не подключается
    // к репозиториям, лишь возвращает DTO — обогащение Contract делает Job.
    public class Contract44DetailParser
    {
        public const string ParserNameCommon = "Goszakupki.Contract44DetailParser.CommonInfo";
        public const string ParserNamePayment = "Goszakupki.Contract44DetailParser.PaymentInfo";

        // URL builder'ы — статика, нужны Job'у при формировании HTTP-запросов.
        public static string BuildCommonInfoUrl(string registryNumber)
            => $"https://zakupki.gov.ru/epz/contract/contractCard/common-info.html?reestrNumber={Uri.EscapeDataString(registryNumber)}";

        public static string BuildPaymentInfoUrl(string registryNumber)
            => $"https://zakupki.gov.ru/epz/contract/contractCard/payment-info-and-target-of-order.html?reestrNumber={Uri.EscapeDataString(registryNumber)}";

        public ParseResult<ContractDetail44> ParseCommonInfo(string html, string sourceUrl)
        {
            var result = new ParseResult<ContractDetail44>
            {
                ParserName = ParserNameCommon,
                SourceUrl = sourceUrl,
                Item = new ContractDetail44()
            };

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var (supplierInn, supplierName) = ExtractFirstSupplier(doc);
            result.Item.SupplierInn = supplierInn;
            result.Item.SupplierName = supplierName;
            result.MarkField("SupplierInn", !string.IsNullOrWhiteSpace(supplierInn));
            result.MarkField("SupplierName", !string.IsNullOrWhiteSpace(supplierName));

            result.Item.TenderRegNumber = ExtractTenderRegNumber(doc);
            result.MarkField("TenderRegNumber", !string.IsNullOrWhiteSpace(result.Item.TenderRegNumber));

            result.Item.ProcurementMethod = ExtractValue(doc,
                "Способ определения поставщика (подрядчика, исполнителя)",
                "Способ определения поставщика");
            result.MarkField("ProcurementMethod", !string.IsNullOrWhiteSpace(result.Item.ProcurementMethod));

            result.Item.ExecutionStartAt = ParseDate(ExtractValue(doc,
                "Дата начала исполнения контракта",
                "Дата начала исполнения"));
            result.MarkField("ExecutionStartAt", result.Item.ExecutionStartAt.HasValue);

            result.Item.ExecutionEndAt = ParseDate(ExtractValue(doc,
                "Дата окончания исполнения контракта",
                "Дата окончания исполнения"));
            result.MarkField("ExecutionEndAt", result.Item.ExecutionEndAt.HasValue);

            result.Item.IsSmp = DetectSmp(doc);
            result.MarkField("IsSmp", result.Item.IsSmp);

            result.Success = true;
            // Critical fail: страница пустая или сменился DOM настолько,
            // что мы не нашли НИЧЕГО — повышаем severity.
            if (result.FieldsExtracted.Count == 0)
            {
                result.Success = false;
                result.FailureCategory = ParseFailureCategory.Structural;
                result.AddIssue(
                    "Contract 44 detail page parsed empty — DOM may have changed",
                    severity: ParseIssueSeverity.Error,
                    selectorXPath: "//section[contains(@class, 'blockInfo__section')]");
            }
            return result;
        }

        public ParseResult<ContractPayment44> ParsePaymentInfo(string html, string sourceUrl)
        {
            var result = new ParseResult<ContractPayment44>
            {
                ParserName = ParserNamePayment,
                SourceUrl = sourceUrl,
                Item = new ContractPayment44()
            };

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var (code, name) = ExtractFirstOkpd(doc);
            result.Item.OkpdCode = code;
            result.Item.OkpdName = name;
            result.MarkField("OkpdCode", !string.IsNullOrWhiteSpace(code));
            result.MarkField("OkpdName", !string.IsNullOrWhiteSpace(name));

            result.Success = !string.IsNullOrWhiteSpace(code);
            if (!result.Success)
            {
                // Не нашли ОКПД — частая ситуация при пустом payment-info,
                // но если страница вернулась с 200 — это значит DOM поменялся.
                // Помечаем как Structural, чтобы попало в health-alerts.
                result.FailureCategory = ParseFailureCategory.Structural;
                result.AddIssue(
                    "ОКПД2 link not found in payment-info table",
                    field: "OkpdCode",
                    severity: ParseIssueSeverity.Warning,
                    selectorXPath: "//a[contains(@href, '/epz/ktru/ktruCard/commonInfo.html?itemId=')]");
            }
            return result;
        }

        private static (string? inn, string? name) ExtractFirstSupplier(HtmlDocument doc)
        {
            // Блок: <h2 class="blockInfo__title">Информация о поставщиках</h2> +
            // таблица с колонкой tableBlock__col_first, внутри которой имя поставщика
            // и section со span'ами "ИНН:" + значение.
            var header = doc.DocumentNode
                .SelectNodes("//h2[contains(@class, 'blockInfo__title')]")
                ?.FirstOrDefault(n => CleanText(n.InnerText).StartsWith(
                    "Информация о поставщиках", StringComparison.OrdinalIgnoreCase));
            if (header == null) return (null, null);

            // Первая колонка-поставщик после h2 — самый надёжный путь через
            // following::, так как table/tr могут быть глубоко в DOM.
            var firstCol = header.SelectSingleNode(
                "following::td[contains(@class, 'tableBlock__col_first')][1]");
            if (firstCol == null) return (null, null);

            // ИНН: ищем span с текстом "ИНН" и берём первый следующий span как значение.
            string? inn = null;
            var innLabel = firstCol.SelectSingleNode(
                ".//span[contains(normalize-space(.), 'ИНН')]");
            if (innLabel != null)
            {
                var innValue = innLabel.SelectSingleNode("following-sibling::span[1]");
                if (innValue != null)
                {
                    var digits = Regex.Replace(CleanText(innValue.InnerText), @"\D+", "");
                    if (digits.Length is 10 or 12) inn = digits;
                }
            }

            // Имя поставщика — все текстовые узлы до первого <section> с ИНН.
            // Идём по child-nodes колонки, накапливая текст до встречи с section.
            var sb = new System.Text.StringBuilder();
            foreach (var child in firstCol.ChildNodes)
            {
                if (child.NodeType == HtmlNodeType.Element &&
                    string.Equals(child.Name, "section", StringComparison.OrdinalIgnoreCase))
                    break;
                var t = CleanText(child.InnerText);
                if (!string.IsNullOrWhiteSpace(t)) sb.AppendLine(t);
            }
            var name = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(name)) name = null;

            return (inn, name);
        }

        private static string? ExtractTenderRegNumber(HtmlDocument doc)
        {
            // <a href="/epz/order/notice/view/common-info.html?regNumber=NNN">
            var link = doc.DocumentNode.SelectSingleNode(
                "//a[contains(@href, '/epz/order/notice/') and contains(@href, 'regNumber=')]");
            if (link == null) return null;

            var href = link.GetAttributeValue("href", "");
            var match = Regex.Match(href, @"regNumber=([0-9]{15,25})");
            return match.Success ? match.Groups[1].Value : null;
        }

        private static (string? code, string? name) ExtractFirstOkpd(HtmlDocument doc)
        {
            // <a href="/epz/ktru/ktruCard/commonInfo.html?itemId=10.32.21.000-00000003">10.32.21.000-00000003</a>
            var link = doc.DocumentNode.SelectSingleNode(
                "//a[contains(@href, '/epz/ktru/ktruCard/commonInfo.html') and contains(@href, 'itemId=')]");
            if (link != null)
            {
                var href = link.GetAttributeValue("href", "");
                var match = Regex.Match(href, @"itemId=(\d{2}\.\d{2}\.\d{2}\.\d{2,3})");
                if (match.Success)
                {
                    // Имя — название объекта закупки, ищем в той же tr/td.
                    var row = link.AncestorsAndSelf()
                        .FirstOrDefault(n => n.Name == "tr");
                    var nameNode = row?
                        .SelectSingleNode(".//div[contains(@class, 'js-expand-all-list--not-count')]");
                    var name = nameNode == null ? null : ShortenName(CleanText(nameNode.InnerText));
                    return (match.Groups[1].Value, name);
                }
            }

            // Fallback: первый код в таблице tableBlock__body со стандартным форматом.
            var fallback = Regex.Match(doc.DocumentNode.InnerText, @"\b\d{2}\.\d{2}\.\d{2}\.\d{2,3}\b");
            return (fallback.Success ? fallback.Value : null, null);
        }

        private static string? ShortenName(string raw)
        {
            // Берём первое предложение/значение до точки или 200 символов.
            var oneLine = Regex.Replace(raw, @"\s+", " ").Trim();
            if (oneLine.Length <= 200) return oneLine;
            var dot = oneLine.IndexOf('.', 50);
            return dot > 0 ? oneLine[..dot].Trim() : oneLine[..200];
        }

        private static bool DetectSmp(HtmlDocument doc)
        {
            // СМП-маркер ищем по нескольким индикаторам.
            // 1) Текст "субъекты малого предпринимательства" в любом section__info.
            // 2) Тег "СМП" как отдельное слово.
            var fullText = CleanText(doc.DocumentNode.InnerText);
            return Regex.IsMatch(fullText, @"\bСМП\b")
                || fullText.Contains("малого предпринимательства", StringComparison.OrdinalIgnoreCase)
                || fullText.Contains("СОНКО", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ExtractValue(HtmlDocument doc, params string[] labels)
        {
            // <span class="section__title">{label}</span><span class="section__info">{value}</span>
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

    // DTO для возврата из ParseCommonInfo (44-ФЗ).
    public class ContractDetail44
    {
        public string? SupplierInn { get; set; }
        public string? SupplierName { get; set; }
        public string? TenderRegNumber { get; set; }
        public string? ProcurementMethod { get; set; }
        public DateTime? ExecutionStartAt { get; set; }
        public DateTime? ExecutionEndAt { get; set; }
        public bool IsSmp { get; set; }
    }

    // DTO для возврата из ParsePaymentInfo (44-ФЗ).
    public class ContractPayment44
    {
        public string? OkpdCode { get; set; }
        public string? OkpdName { get; set; }
    }
}
