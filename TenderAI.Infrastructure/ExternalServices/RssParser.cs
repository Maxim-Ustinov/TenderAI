using System.Net.Http;
using System.Xml.Linq;
using TenderAI.Core.Entities;
using System.Text.RegularExpressions;
using System.Net;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class Parser
    {
        private readonly AppDbContext _db;
        public Parser(AppDbContext db)
        {
            _db = db;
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
                string title = item.Element("title").Value;
                string pubDate = item.Element("pubDate").Value;
                string author = item.Element("author").Value;
                string link = item.Element("link").Value;
                var description = item.Element("description").Value;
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
                if (matchBudget.Success && decimal.TryParse(matchBudget.Groups[1].Value, out var parsed))
                {
                    budget = parsed;
                }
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
                    ExternalId = matchExternalId.Success ? matchExternalId.Groups[1].Value : null,
                    Id = Guid.NewGuid()
                };
                if (_db.Tenders.Any(t => t.ExternalId == tender.ExternalId) == false)
                {
                    tenders.Add(tender);
                }
            }            
            _db.Tenders.AddRange(tenders);
            await _db.SaveChangesAsync();
            return tenders;
        }
    }
}





