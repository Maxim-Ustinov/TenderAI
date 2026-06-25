using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер реестра контрактов 44-ФЗ — страница поиска `/epz/contract/search/results.html`.
    // Извлекает базовые поля контракта со страницы списка. Детальные поля
    // (SupplierInn, OkpdCode, InitialPrice через родительский Tender) дополняет
    // Contract44DetailParser в Блоке 3.2.
    //
    // CustomerInn передаётся внешним аргументом: мы парсим контракты конкретного
    // заказчика по запросу `?customerInn=NNN`, в карточках ИНН не дублируется.
    public class Contracts44ListParser
    {
        public const string ParserName = "Goszakupki.Contracts44ListParser";
        private const int LawType = 44;

        // Фильтр заказчика на реестре контрактов — customerIdOrg (составной токен
        // "-1:{имя}zZzZzZzZ{ИНН}zZzZ{КПП}zZ{ОГРН}"), а НЕ customerInn: последний
        // zakupki молча игнорирует и отдаёт весь реестр. Имя необязательно,
        // ИНН+КПП+ОГРН — обязательны (один ИНН не фильтрует).
        public static string BuildSearchUrl(
            string customerInn, string? customerKpp = null, string? customerOgrn = null,
            int pageNumber = 1, int recordsPerPage = 50)
        {
            var customerIdOrg = $"-1:zZzZzZzZ{customerInn}zZzZ{customerKpp}zZ{customerOgrn}";
            return "https://zakupki.gov.ru/epz/contract/search/results.html"
                   + $"?customerIdOrg={Uri.EscapeDataString(customerIdOrg)}"
                   + "&fz44=on"
                   + "&contractStageList_0=on&contractStageList_1=on"
                   + "&contractStageList_2=on&contractStageList_3=on"
                   + "&contractStageList=0%2C1%2C2%2C3"
                   + "&sortBy=UPDATE_DATE"
                   + $"&pageNumber={pageNumber}"
                   + "&sortDirection=false"
                   + $"&recordsPerPage=_{recordsPerPage}"
                   + "&showLotsInfoHidden=false";
        }

        public ParseResult<List<Contract>> ParseSearchPage(string html, string sourceUrl, string customerInn)
        {
            var result = new ParseResult<List<Contract>>
            {
                ParserName = ParserName,
                SourceUrl = sourceUrl,
                Item = new List<Contract>()
            };

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var cards = doc.DocumentNode.SelectNodes(
                "//div[contains(@class, 'search-registry-entry-block')]");
            if (cards == null || cards.Count == 0)
            {
                if (GoszakupkiSearchEmptyDetector.IsEmpty(doc))
                {
                    result.Success = true;
                    return result;
                }

                result.Success = false;
                result.FailureCategory = ParseFailureCategory.Structural;
                result.AddIssue(
                    "No contract cards found on search page",
                    field: "SearchCards",
                    severity: ParseIssueSeverity.Error,
                    selectorXPath: "//div[contains(@class, 'search-registry-entry-block')]");
                return result;
            }

            foreach (var card in cards)
            {
                var contract = ParseCard(card, customerInn, result);
                if (contract != null)
                    result.Item.Add(contract);
            }

            result.Success = result.Item.Count > 0;
            if (!result.Success)
                result.FailureCategory = ParseFailureCategory.Semantic;
            return result;
        }

        private static Contract? ParseCard(HtmlNode card, string customerInn, ParseResult<List<Contract>> result)
        {
            var registryNumber = ExtractRegistryNumber(card);
            if (string.IsNullOrWhiteSpace(registryNumber))
            {
                result.AddIssue(
                    "Card without registry number — skipped",
                    field: "RegistryNumber",
                    severity: ParseIssueSeverity.Error,
                    selectorXPath: ".//div[contains(@class, 'registry-entry__header-mid__number')]/a");
                result.MarkField("RegistryNumber", extracted: false);
                return null;
            }
            result.MarkField("RegistryNumber", extracted: true);

            var stage = ExtractStage(card);
            result.MarkField("Stage", !string.IsNullOrWhiteSpace(stage));

            var finalPrice = ExtractFinalPrice(card);
            result.MarkField("FinalPrice", finalPrice.HasValue);

            var concludedAt = ExtractDate(card, "Заключение контракта");
            result.MarkField("ConcludedAt", concludedAt.HasValue);

            var executionEndAt = ExtractDate(card, "Срок исполнения");
            result.MarkField("ExecutionEndAt", executionEndAt.HasValue);

            var detailUrl = ExtractRegistryHref(card);
            result.MarkField("Url", !string.IsNullOrWhiteSpace(detailUrl));

            var stageNormalized = (stage ?? "").Trim();
            var isTerminated = stageNormalized.StartsWith("Исполнение прекращено",
                StringComparison.OrdinalIgnoreCase);

            var now = DateTime.UtcNow;
            return new Contract
            {
                Id = Guid.NewGuid(),
                RegistryNumber = registryNumber,
                LawType = LawType,
                CustomerInn = customerInn,
                Stage = stageNormalized,
                FinalPrice = finalPrice,
                ConcludedAt = concludedAt,
                ExecutionEndAt = executionEndAt,
                IsTerminated = isTerminated,
                Url = detailUrl,
                LastSyncedAt = now,
                CreatedAt = now
            };
        }

        private static string? ExtractRegistryNumber(HtmlNode card)
        {
            // <a href="...reestrNumber=3244304268426000009">№ 3244304268426000009</a>
            var link = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-mid__number')]/a");
            if (link == null) return null;

            var href = link.GetAttributeValue("href", "");
            var match = Regex.Match(href, @"reestrNumber=([0-9]{15,20})");
            if (match.Success) return match.Groups[1].Value;

            // Fallback: первое подряд из 15+ цифр в тексте ссылки.
            var text = CleanText(link.InnerText);
            var inner = Regex.Match(text, @"\b\d{15,20}\b");
            return inner.Success ? inner.Value : null;
        }

        private static string? ExtractRegistryHref(HtmlNode card)
        {
            var link = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-mid__number')]/a");
            if (link == null) return null;

            var href = link.GetAttributeValue("href", "");
            return string.IsNullOrWhiteSpace(href) ? null : ToAbsoluteUrl(href);
        }

        private static string? ExtractStage(HtmlNode card)
        {
            var node = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-mid__title')]");
            return node == null ? null : CleanText(node.InnerText);
        }

        private static decimal? ExtractFinalPrice(HtmlNode card)
        {
            var node = card.SelectSingleNode(
                ".//div[contains(@class, 'price-block__value')]");
            return node == null ? null : ParseDecimal(node.InnerText);
        }

        private static DateTime? ExtractDate(HtmlNode card, string labelStartsWith)
        {
            // <div class="data-block__title">Заключение контракта</div>
            // <div class="data-block__value">19.01.2026</div>
            var titles = card.SelectNodes(".//div[contains(@class, 'data-block__title')]");
            if (titles == null) return null;

            foreach (var title in titles)
            {
                var titleText = CleanText(title.InnerText);
                if (!titleText.StartsWith(labelStartsWith, StringComparison.OrdinalIgnoreCase))
                    continue;

                var value = title.SelectSingleNode(
                    "following-sibling::div[contains(@class, 'data-block__value')][1]");
                if (value == null) continue;

                var parsed = ParseDate(value.InnerText);
                if (parsed.HasValue) return parsed;
            }
            return null;
        }

        private static decimal? ParseDecimal(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var clean = HtmlEntity.DeEntitize(raw);
            // "134 850,00 ₽" → "134850.00"
            var digits = Regex.Replace(clean, @"[^\d,\.]", "")
                .Replace(",", ".");
            // Если несколько точек — последняя десятичная, остальные тысячные.
            var lastDot = digits.LastIndexOf('.');
            if (lastDot > 0)
                digits = digits[..lastDot].Replace(".", "") + digits[lastDot..];

            return decimal.TryParse(digits, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)
                ? v
                : null;
        }

        private static DateTime? ParseDate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var match = Regex.Match(raw, @"\b(\d{2}\.\d{2}\.\d{4})\b");
            if (!match.Success) return null;

            return DateTime.TryParseExact(
                match.Groups[1].Value,
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed)
                ? parsed
                : null;
        }

        private static string CleanText(string raw) => GoszakupkiText.Clean(raw);

        private static string ToAbsoluteUrl(string href)
        {
            if (href.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return href;
            return "https://zakupki.gov.ru" + (href.StartsWith('/') ? href : "/" + href);
        }
    }
}
