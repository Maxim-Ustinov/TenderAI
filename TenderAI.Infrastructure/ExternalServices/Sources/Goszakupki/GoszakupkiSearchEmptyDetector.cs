using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Общий детектор пустой выдачи для search-страниц zakupki.gov.ru.
    // Парсеры 44/223 (реестр контрактов, поиск тендеров) используют его,
    // чтобы отличить легитимный кейс «0 результатов» (Success=true с пустым
    // списком) от структурной поломки DOM (Success=false).
    //
    // Почему числовой парсинг, а не regex по «0 запис...»: фразу ЕИС может
    // менять (Tenderplan уже видел и «Найдено: 0», и «Всего записей: 0»).
    // Извлекаем число перед «запис...» — устойчиво и к новым формулировкам.
    internal static class GoszakupkiSearchEmptyDetector
    {
        public static bool IsEmpty(HtmlDocument doc)
        {
            var totalText = CleanText(doc.DocumentNode.SelectSingleNode(
                "//div[contains(@class, 'search-results__total')]")?.InnerText ?? "");

            if (!string.IsNullOrEmpty(totalText)
                && TryReadRecordCount(totalText, out var count)
                && count == 0)
                return true;

            var noResultsNode = doc.DocumentNode.SelectSingleNode(
                "//*[not(self::script) and not(self::style)"
                + " and contains(normalize-space(text()), 'По заданным параметрам результаты не найдены')]");
            return noResultsNode != null;
        }

        private static bool TryReadRecordCount(string totalText, out long count)
        {
            // Захватываем число (с возможным разделителем тысяч пробелом)
            // непосредственно перед словоформой «запис...» — «1 234 записей»,
            // «0 записей», «12 записей».
            var match = Regex.Match(totalText,
                @"(?<![\d.])(\d+(?:\s\d{3})*)\s*запис", RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                count = 0;
                return false;
            }

            var digits = Regex.Replace(match.Groups[1].Value, @"\s+", "");
            return long.TryParse(digits, out count);
        }

        private static string CleanText(string raw) => GoszakupkiText.Clean(raw);
    }
}
