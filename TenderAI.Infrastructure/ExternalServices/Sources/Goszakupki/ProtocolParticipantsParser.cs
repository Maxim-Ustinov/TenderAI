using System.Text.RegularExpressions;
using HtmlAgilityPack;
using TenderAI.Core.DTOs;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер числа участников из протокола подведения итогов (44-ФЗ).
    // Источник — страница protocol-bid-list.html: единственная в цепочке, что
    // отдаётся серверным HTML (common-info / supplier-results / event-journal —
    // JS-shell, нам не подходят). Подтверждено на ЭА (ea20) сводкой:
    //   «Подано заявок N (из них соответствует требованиям: M ; отклонено: K)».
    //
    // Цепочка получения (оркестрация — в Job, не здесь):
    //   1) common-info (generic /order/notice/view/...) → редирект выдаёт код процедуры
    //   2) {proc}/view/supplier-results.html?regNumber=N → protocolId «подведения итогов»
    //   3) {proc}/view/protocol/protocol-bid-list.html?regNumber=N&protocolId=P → сводка
    //
    // Оговорки v1: подтверждено только на 44-ФЗ ЭА (ea20). Иные процедуры
    // (конкурс/котировки) и 223-ФЗ — best-effort; нераспознанная сводка даёт
    // Structural-fail (попадёт в health-alerts), Job всё равно проставит маркер.
    public class ProtocolParticipantsParser
    {
        public const string ParserName = "Goszakupki.ProtocolParticipantsParser.BidList";

        // --- URL builder'ы (статика для Job) ---
        public static string BuildNoticeCommonInfoUrl(string regNumber)
            => $"https://zakupki.gov.ru/epz/order/notice/view/common-info.html?regNumber={Uri.EscapeDataString(regNumber)}";

        public static string BuildSupplierResultsUrl(string procedure, string regNumber)
            => $"https://zakupki.gov.ru/epz/order/notice/{procedure}/view/supplier-results.html?regNumber={Uri.EscapeDataString(regNumber)}";

        public static string BuildBidListUrl(string procedure, string regNumber, string protocolId)
            => $"https://zakupki.gov.ru/epz/order/notice/{procedure}/view/protocol/protocol-bid-list.html?regNumber={Uri.EscapeDataString(regNumber)}&protocolId={Uri.EscapeDataString(protocolId)}";

        // Код процедуры из итогового URL common-info после редиректа:
        // .../notice/ea20/view/common-info.html → "ea20".
        public static string? ExtractProcedureCode(string effectiveUrl)
        {
            var m = Regex.Match(effectiveUrl, @"/notice/([a-z0-9]+)/view/", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        // protocolId протокола подведения итогов со страницы supplier-results:
        // ссылка вида /protocol/protocol-main-info.html?...&protocolId=NNN. Берём первую
        // (для ЭА итоговый протокол один; при нескольких — v1-упрощение).
        public static string? ExtractFinalProtocolId(string supplierResultsHtml)
        {
            var m = Regex.Match(supplierResultsHtml,
                @"/protocol/[a-z-]+\.html\?[^""']*protocolId=(\d+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        // --- Основной разбор bid-list ---
        public ParseResult<ProtocolParticipants> ParseBidList(string html, string sourceUrl)
        {
            var result = new ParseResult<ProtocolParticipants>
            {
                ParserName = ParserName,
                SourceUrl = sourceUrl,
                Item = new ProtocolParticipants()
            };

            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var text = Normalize(GoszakupkiText.Clean(doc.DocumentNode.InnerText));

            // Все три числа берём из окна сводки, начиная с «подано заявок», чтобы
            // не зацепить значения из строк таблицы участников ниже.
            var idx = text.IndexOf("подано заявок", StringComparison.OrdinalIgnoreCase);
            var window = idx >= 0 ? text.Substring(idx, Math.Min(220, text.Length - idx)) : "";

            result.Item.SubmittedCount = ExtractAfter(window, "подано заявок");
            result.MarkField("SubmittedCount", result.Item.SubmittedCount.HasValue);

            result.Item.AdmittedCount = ExtractAfter(window, "соответствует требованиям");
            result.MarkField("AdmittedCount", result.Item.AdmittedCount.HasValue);

            result.Item.RejectedCount = ExtractAfter(window, "отклонено");
            result.MarkField("RejectedCount", result.Item.RejectedCount.HasValue);

            result.Success = result.Item.SubmittedCount.HasValue;
            if (!result.Success)
            {
                // Нет «Подано заявок N» — JS-shell / сменился DOM / страница не та.
                result.FailureCategory = ParseFailureCategory.Structural;
                result.AddIssue(
                    "Protocol bid-list: 'Подано заявок N' summary not found",
                    field: "SubmittedCount",
                    severity: ParseIssueSeverity.Error);
            }
            else if (result.Item.AdmittedCount.HasValue && result.Item.RejectedCount.HasValue
                     && result.Item.SubmittedCount.Value
                        != result.Item.AdmittedCount.Value + result.Item.RejectedCount.Value)
            {
                // Подано должно равняться допущено + отклонено. Расхождение —
                // признак, что регулярка зацепила не те числа (дрейф вёрстки).
                result.AddIssue(
                    $"Participant counts inconsistent: submitted={result.Item.SubmittedCount} " +
                    $"!= admitted+rejected={result.Item.AdmittedCount + result.Item.RejectedCount}",
                    severity: ParseIssueSeverity.Warning);
            }
            return result;
        }

        // Первое число после метки (между меткой и числом — двоеточие/пробелы/скобки,
        // не более 10 не-цифровых символов, чтобы не дотянуться до далёкого числа).
        private static int? ExtractAfter(string text, string label)
        {
            var m = Regex.Match(text, Regex.Escape(label) + @"[^\d]{0,10}(\d+)",
                RegexOptions.IgnoreCase);
            return m.Success && int.TryParse(m.Groups[1].Value, out var n) ? n : null;
        }

        private static string Normalize(string raw)
            => raw.Replace("ё", "е", StringComparison.OrdinalIgnoreCase);
    }

    // DTO для возврата из ParseBidList.
    public class ProtocolParticipants
    {
        public int? SubmittedCount { get; set; }   // подано заявок
        public int? AdmittedCount { get; set; }    // допущено (соответствует требованиям)
        public int? RejectedCount { get; set; }    // отклонено
    }
}
