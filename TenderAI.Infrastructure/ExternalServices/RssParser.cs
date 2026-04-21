using System.Net.Http;
using System.Xml.Linq;
using TenderAI.Core.Entities;
using System.Text.RegularExpressions;
using System.Net;
using TenderAI.Infrastructure.Database;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class Parser
    {
        private readonly AppDbContext _db;
        private readonly ILogger<Parser> _logger;
        public Parser(AppDbContext db, ILogger<Parser> logger)
        {
            _db = db;
            _logger = logger;

        }
        /*
                public async Task<string> Parsing()
                {
                    var client = new HttpClient();
                    var response = await client.GetStringAsync("https://zakupki.gov.ru/epz/order/extendedsearch/rss.html");
                    https://zakupki.gov.ru/epz/order/extendedsearch/rss.html - Ссылка на RSS
                    return response;
                }
        */
        public Task<string> Parsing()
        {
            var response = File.ReadAllTextAsync("test_rss.xml");
            return response;
        }

        public async Task<List<Tender>> UnParse()
        {
            List<Tender> tenders = new List<Tender>();
            var xmlString = await Parsing();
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
                var author = item.Element("author")?.Value;
                if (author == null) continue;
                var link = item.Element("link")?.Value;
                if (link == null) continue;
                var description = item.Element("description")?.Value;
                if (description == null) continue;
                description = WebUtility.HtmlDecode(description);
                var matchBudget = Regex.Match(description, @"Начальная цена контракта: </strong>(.+?)<strong>");
                var matchUpdate = Regex.Match(description, @"Обновлено: </strong>(.+?)<br/>");
                var matchLawType = Regex.Match(description, @"Размещение выполняется по: </strong>(.+?)<br/>");
                var matchTitle = Regex.Match(description, @"Наименование объекта закупки: </strong>(.+?)<br/>");
                var matchStage = Regex.Match(description, @"Этап размещения: </strong>(.+?)<br/>");
                var matchExternalId = Regex.Match(title, @"№(\d+)");
                if (matchTitle.Success)
                {
                    title = matchTitle.Groups[1].Value;
                }
                decimal? budget = null;
                if (matchBudget.Success)
                {
                    var raw = matchBudget.Groups[1].Value;
                    var cleaned = Regex.Replace(raw, @"[^\d.,]", "");
                    cleaned = cleaned.Replace(",", ".");
                    if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                        {
                            budget = parsed;
                        }
                }
                if (!matchExternalId.Success) continue;
                var tender = new Tender
                {
                    Title = title,
                    PublishedAt = DateTime.Parse(pubDate).ToUniversalTime(),
                    CustomerName = author,
                    Url = "https://zakupki.gov.ru" + link,
                    Budget = budget,
                    UpdatedAt = matchUpdate.Success ? DateTime.SpecifyKind(DateTime.ParseExact(matchUpdate.Groups[1].Value, "dd.MM.yyyy", null), DateTimeKind.Utc) : null,
                    LawType = matchLawType.Success ? matchLawType.Groups[1].Value : null,
                    Stage = matchStage.Success ? matchStage.Groups[1].Value : null,
                    ExternalId = matchExternalId.Groups[1].Value,
                    Id = Guid.NewGuid()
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
    }
}





