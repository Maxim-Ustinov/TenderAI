using HtmlAgilityPack;
using TenderAI.Core.Entities;
using TenderAI.Core.Constants;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер карточки тендера со страницы поиска zakupki.gov.ru
    // (https://zakupki.gov.ru/epz/order/extendedsearch/results.html).
    //
    // Извлекает базовые поля для отображения в ленте и AI-скоринга:
    // ExternalId, Url, LawType, TenderType, Stage, Title, Customer.Organization,
    // ContractPrice.StartPrice, PublishedAt, UpdatedAt.
    //
    // Детальные поля (Email, телефон, дедлайны и т.п.) — за GoszakupkiParser
    // на детальной странице тендера, дёргает HtmlParseJob.
    public class GoszakupkiSearchCardParser
    {
        public const string SourcePlatformName = "ЕИС zakupki.gov.ru";

        // Парсит все карточки в HTML-документе страницы поиска.
        public List<Tender> ParseDocument(HtmlDocument doc)
        {
            var cards = doc.DocumentNode.SelectNodes(
                "//div[contains(@class, 'search-registry-entry-block')]");
            if (cards == null) return new List<Tender>();

            var result = new List<Tender>();
            foreach (var card in cards)
            {
                var tender = ParseCard(card);
                if (tender != null) result.Add(tender);
            }
            return result;
        }

        // Парсит одну карточку. Возвращает null если структура неожиданная.
        public Tender? ParseCard(HtmlNode card)
        {
            var numberLink = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-mid__number')]/a");
            if (numberLink == null) return null;

            var url = numberLink.GetAttributeValue("href", "");
            if (string.IsNullOrEmpty(url)) return null;
            if (url.StartsWith('/'))
                url = "https://zakupki.gov.ru" + url;
            var externalIdMatch = Regex.Match(url, @"regNumber=(\d+)");
            if (!externalIdMatch.Success) return null;
            var externalId = externalIdMatch.Groups[1].Value;

            var (lawType, tenderType) = ParseHeaderTopTitle(card, url);
            var stage = ParseStage(card);
            var (title, customer) = ParseBodyBlocks(card);
            var (startPrice, currency) = ParsePrice(card);
            var publishedAt = ExtractDate(card, "Размещено");
            var updatedAt = ExtractDate(card, "Обновлено");
            // Регион — только из названия заказчика, НЕ из всего текста карточки.
            // В полном InnerText "Москва" может встретиться в названии объекта
            // ("поставка в Москву") и дать ложный код 77. Если в названии
            // заказчика региона нет — оставляем null: HtmlParseJob дотянет регион
            // с детальной страницы (там есть точное поле "Регион"/адрес).
            var regionCode = RegionMap.ResolveCodeFromText(customer);
            var customerEntity = !string.IsNullOrEmpty(customer) || regionCode != null
                ? new Customer
                {
                    Organization = customer,
                    Region = regionCode != null ? RegionMap.GetName(regionCode) : null
                }
                : null;

            return new Tender
            {
                Id = Guid.NewGuid(),
                ExternalId = externalId,
                Url = url,
                SourcePlatform = SourcePlatformName,
                LawType = lawType,
                TenderType = tenderType,
                Stage = stage,
                Title = title,
                PublishedAt = publishedAt,
                UpdatedAt = updatedAt,
                RegionCode = regionCode,
                Customer = customerEntity,
                ContractPrice = startPrice.HasValue ? new ContractPrice
                {
                    StartPrice = startPrice,
                    Currency = string.IsNullOrEmpty(currency) ? "РОССИЙСКИЙ РУБЛЬ" : currency
                } : null
            };
        }

        // "44-ФЗ\nЭлектронный аукцион" → (LawType, TenderType). Fallback по URL.
        private static (string lawType, string? tenderType) ParseHeaderTopTitle(HtmlNode card, string url)
        {
            var node = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-top__title')]");
            string? lawType = null;
            string? tenderType = null;
            if (node != null)
            {
                var lines = HtmlEntity.DeEntitize(node.InnerText)
                    .Split('\n')
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrEmpty(l))
                    .ToList();
                if (lines.Count >= 1) lawType = lines[0];
                if (lines.Count >= 2) tenderType = lines[1];
            }
            lawType ??= url.Contains("/223/") ? "223-ФЗ" : "44-ФЗ";
            return (lawType, tenderType);
        }

        private static string? ParseStage(HtmlNode card)
        {
            var stageNode = card.SelectSingleNode(
                ".//div[contains(@class, 'registry-entry__header-mid__title')]");
            return stageNode != null ? CleanText(stageNode.InnerText) : null;
        }

        // Body-blocks с метками "Объект закупки", "Заказчик".
        private static (string? title, string? customer) ParseBodyBlocks(HtmlNode card)
        {
            string? title = null;
            string? customer = null;
            var blocks = card.SelectNodes(".//div[contains(@class, 'registry-entry__body-block')]");
            if (blocks == null) return (null, null);

            foreach (var block in blocks)
            {
                var titleNode = block.SelectSingleNode(".//div[contains(@class, 'registry-entry__body-title')]");
                if (titleNode == null) continue;
                var label = CleanText(titleNode.InnerText);

                var valueNode = block.SelectSingleNode(".//div[contains(@class, 'registry-entry__body-value')]")
                             ?? block.SelectSingleNode(".//div[contains(@class, 'registry-entry__body-href')]//a");
                if (valueNode == null) continue;
                var value = CleanText(valueNode.InnerText);

                if (label.Contains("Объект закупки", StringComparison.OrdinalIgnoreCase))
                    title = value;
                else if (label.Contains("Заказчик", StringComparison.OrdinalIgnoreCase))
                    customer = value;
            }
            return (title, customer);
        }

        private static (decimal? startPrice, string? currency) ParsePrice(HtmlNode card)
        {
            var priceNode = card.SelectSingleNode(".//div[contains(@class, 'price-block__value')]");
            if (priceNode == null) return (null, null);
            var priceText = HtmlEntity.DeEntitize(priceNode.InnerText).Trim();
            var startPrice = ParsePriceText(priceText);
            var currency = priceText.Contains('₽') ? "РОССИЙСКИЙ РУБЛЬ" : null;
            return (startPrice, currency);
        }

        private static DateTime? ExtractDate(HtmlNode card, string label)
        {
            var titles = card.SelectNodes(".//div[contains(@class, 'data-block__title')]");
            if (titles == null) return null;
            foreach (var t in titles)
            {
                if (!CleanText(t.InnerText).Contains(label, StringComparison.OrdinalIgnoreCase)) continue;
                var value = t.SelectSingleNode("following-sibling::div[contains(@class, 'data-block__value')][1]");
                if (value == null) continue;
                var s = CleanText(value.InnerText);
                if (DateTime.TryParseExact(s, "dd.MM.yyyy", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d))
                    return d;
            }
            return null;
        }

        private static string CleanText(string raw) =>
            Regex.Replace(HtmlEntity.DeEntitize(raw).Trim(), @"\s+", " ");

        private static decimal? ParsePriceText(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var cleaned = Regex.Replace(raw, @"[^\d,.\-]", "").Replace(",", ".");
            return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;
        }
    }
}
