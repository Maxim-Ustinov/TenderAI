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
            catch(Exception e)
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
                    var tender = new Tender
                    {
                        LawType = link.Contains("/223/") ? "223-ФЗ" : "44-ФЗ",
                        PublishedAt = DateTime.Parse(pubDate, CultureInfo.InvariantCulture).ToUniversalTime(),
                        Url = link,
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





