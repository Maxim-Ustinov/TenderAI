using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер реестра договоров 223-ФЗ — страница `/epz/contractfz223/search/results.html`.
    // DOM-каркас совпадает с 44-ФЗ (`search-registry-entry-block` + `registry-entry__*`),
    // но:
    //   - href карточки ведёт на `card/contract-info.html?id=N`, не на `?reestrNumber=`;
    //   - RegistryNumber выводится в inner-text ссылки ("№ 5...");
    //   - label дат — "Заключение договора" / "Размещено" / "Обновлено", а не "...контракта";
    //   - price — "Цена договора";
    //   - SupplierInn чаще всего отсутствует (закон не обязывает раскрывать поставщика).
    public class Contracts223ListParser
    {
        public const string ParserName = "Goszakupki.Contracts223ListParser";
        private const int LawType = 223;

        // См. Contracts44ListParser.BuildSearchUrl: фильтр заказчика — customerIdOrg
        // (ИНН+КПП+ОГРН), а не customerInn (тот игнорируется реестром договоров).
        public static string BuildSearchUrl(
            string customerInn, string? customerKpp = null, string? customerOgrn = null,
            int pageNumber = 1, int recordsPerPage = 50)
        {
            var customerIdOrg = $"-1:zZzZzZzZ{customerInn}zZzZ{customerKpp}zZ{customerOgrn}";
            return "https://zakupki.gov.ru/epz/contractfz223/search/results.html"
                   + $"?customerIdOrg={Uri.EscapeDataString(customerIdOrg)}"
                   + "&statuses_0=on&statuses=0"
                   + "&currencyId=-1"
                   + "&sortBy=BY_UPDATE_DATE"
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
                    "No contract cards found on 223 search page",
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
            var (registryNumber, sourceInternalId, href) = ExtractIdentity(card);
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
            result.MarkField("SourceInternalId", !string.IsNullOrWhiteSpace(sourceInternalId));
            result.MarkField("Url", !string.IsNullOrWhiteSpace(href));

            var stage = ExtractStage(card);
            result.MarkField("Stage", !string.IsNullOrWhiteSpace(stage));

            var finalPrice = ExtractFinalPrice(card);
            result.MarkField("FinalPrice", finalPrice.HasValue);

            var concludedAt = ExtractDate(card, "Заключение договора");
            result.MarkField("ConcludedAt", concludedAt.HasValue);

            var executionEndAt = ExtractDate(card, "Срок исполнения");
            result.MarkField("ExecutionEndAt", executionEndAt.HasValue);

            // 223-ФЗ обычно не использует терминологию "Исполнение прекращено".
            // Чаще встречается "Исполнение прекращено" / "Договор расторгнут".
            // Учитываем оба варианта.
            var stageNormalized = (stage ?? "").Trim();
            var isTerminated = stageNormalized.IndexOf("прекращ",
                StringComparison.OrdinalIgnoreCase) >= 0
                || stageNormalized.IndexOf("расторгн",
                StringComparison.OrdinalIgnoreCase) >= 0;

            var now = DateTime.UtcNow;
            return new Contract
            {
                Id = Guid.NewGuid(),
                RegistryNumber = registryNumber,
                LawType = LawType,
                SourceInternalId = sourceInternalId,
                CustomerInn = customerInn,
                Stage = stageNormalized,
                FinalPrice = finalPrice,
                ConcludedAt = concludedAt,
                ExecutionEndAt = executionEndAt,
                IsTerminated = isTerminated,
                Url = href,
                LastSyncedAt = now,
                CreatedAt = now
            };
        }

        private static (string? registry, string? internalId, string? href) ExtractIdentity(HtmlNode card)
        {
            var link = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-mid__number')]/a");
            if (link == null) return (null, null, null);

            var href = link.GetAttributeValue("href", "");
            var abs = string.IsNullOrWhiteSpace(href) ? null : ToAbsoluteUrl(href);

            // SourceInternalId — параметр ?id=N в URL детальной страницы.
            var idMatch = Regex.Match(href, @"[?&]id=(\d+)");
            var internalId = idMatch.Success ? idMatch.Groups[1].Value : null;

            // RegistryNumber — в тексте ссылки после "№".
            var text = CleanText(link.InnerText);
            var regMatch = Regex.Match(text, @"\b\d{15,25}\b");
            var registry = regMatch.Success ? regMatch.Value : null;

            return (registry, internalId, abs);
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
            var digits = Regex.Replace(clean, @"[^\d,\.]", "").Replace(",", ".");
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
