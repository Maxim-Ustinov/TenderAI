using System.Xml.Linq;
using TenderAI.Core.Entities;
using System.Text.RegularExpressions;
using TenderAI.Infrastructure.Database;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Hangfire;
using TenderAI.Infrastructure.Jobs;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class Parser
    {
        private readonly HttpClient _httpClient;
        private readonly AppDbContext _db;
        private readonly ILogger<Parser> _logger;
        public Parser(HttpClient httpClient, AppDbContext db, ILogger<Parser> logger)
        {
            _httpClient = httpClient;
            _db = db;
            _logger = logger;

        }
        private async Task<string?> Parsing()
        {
            try
            {
                var response = await _httpClient.GetStringAsync("https://zakupki.gov.ru/epz/order/extendedsearch/rss.html?recordsPerPage=_500");
                return response;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to fetch RSS from zakupki");
                return null;
            }
        }

        public async Task<List<Tender>> UnParse()
        {
            List<Tender> tenders = new List<Tender>();
            var xmlString = await Parsing();
            if (string.IsNullOrEmpty(xmlString))
            {
                _logger.LogWarning("RSS feed returned empty, skipping cycle");
                return new List<Tender>();
            }
            XDocument elements = XDocument.Parse(xmlString);
            var items = elements.Descendants("item");
            foreach (var item in items)
            {
                string? title = null;
                try
                {
                    title = item.Element("title")?.Value;
                    if (title == null) continue;
                    var pubDate = item.Element("pubDate")?.Value;
                    if (pubDate == null) continue;
                    var link = item.Element("link")?.Value;
                    if (link == null) continue;
                    var matchExternalId = Regex.Match(title, @"№(\d+)");
                    if (!matchExternalId.Success) continue;
                    var desc = item.Element("description")?.Value ?? "";
                    desc = System.Net.WebUtility.HtmlDecode(desc);

                    var titleField = Extract(desc, "Наименование объекта закупки");
                    var customerField = Extract(desc, "Наименование Заказчика");
                    var priceField = Extract(desc, "Начальная цена контракта");
                    var currencyField = Extract(desc, "Валюта");
                    var stageField = Extract(desc, "Этап размещения");

                    var typeMatch = Regex.Match(desc, @"Найденный результат:</strong><br/?>\s*<strong>([^<]+)</strong>");
                    var tenderTypeField = typeMatch.Success ? typeMatch.Groups[1].Value.Trim() : null;

                    var tender = new Tender
                    {
                        Id = Guid.NewGuid(),
                        ExternalId = matchExternalId.Groups[1].Value,
                        Url = link,
                        LawType = link.Contains("/223/") ? "223-ФЗ" : "44-ФЗ",
                        PublishedAt = DateTime.Parse(pubDate, CultureInfo.InvariantCulture).ToUniversalTime(),
                        Title = titleField,
                        Stage = stageField,
                        TenderType = tenderTypeField,
                        Customer = !string.IsNullOrEmpty(customerField) ? new Customer
                        {
                            Organization = customerField
                        } : null,
                        ContractPrice = priceField != null ? new ContractPrice
                        {
                            StartPrice = ParsePrice(priceField),
                            Currency = string.IsNullOrEmpty(currencyField) ? "РОССИЙСКИЙ РУБЛЬ" : currencyField
                        } : null
                    };

                    tenders.Add(tender);
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e, "Failed to parse RSS item: {Title}", title);
                }
            }
            var incomingIds = tenders.Select(t => t.ExternalId).ToList();
            var existingIds = _db.Tenders
                .Where(t => incomingIds.Contains(t.ExternalId))
                .Select(t => t.ExternalId)
                .ToHashSet();

            var newTenders = tenders.Where(t => !existingIds.Contains(t.ExternalId)).ToList();
            _logger.LogInformation("Parsed {Count} new tenders", newTenders.Count);
            _db.Tenders.AddRange(newTenders);
            await _db.SaveChangesAsync();
            return newTenders;
        }

        private static string? Extract(string text, string label)
        {
            var pattern = $@"{Regex.Escape(label)}:\s*</strong>([^<]+)<";
            var m = Regex.Match(text, pattern);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        private static decimal? ParsePrice(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = System.Net.WebUtility.HtmlDecode(raw);
            var cleaned = Regex.Replace(raw, @"[^\d,.]", "").Replace(",", ".");
            return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;
        }


    }
}





