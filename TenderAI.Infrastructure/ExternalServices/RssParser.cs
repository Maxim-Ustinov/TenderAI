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
                    var link = item.Element("link")?.Value;
                    if (link == null) continue;
                    var matchExternalId = Regex.Match(title, @"№(\d+)");
                    if (!matchExternalId.Success) continue;
                    var tender = new Tender
                    {
                        PublishedAt = DateTime.Parse(pubDate, CultureInfo.InvariantCulture).ToUniversalTime(),
                        Url = "https://zakupki.gov.ru" + link,
                        ExternalId = matchExternalId.Groups[1].Value,
                        Id = Guid.NewGuid(),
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
            if (newTenders.Any())
            {
                BackgroundJob.Enqueue<HtmlParseJob>(job => job.Run());
            }
            return newTenders;
        }
    }
}





