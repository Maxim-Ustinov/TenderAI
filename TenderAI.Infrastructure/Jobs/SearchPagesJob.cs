using HtmlAgilityPack;
using TenderAI.Core.Entities;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using Microsoft.Extensions.Logging;

namespace TenderAI.Infrastructure.Jobs
{
    // Orchestrator: дёргает HTML-страницу поиска zakupki.gov.ru → SearchCardParser → дедуп → SaveChanges.
    // Парсинг HTML-карточек инкапсулирован в SearchCardParser; job сам ничего не разбирает.
    public class SearchPagesJob
    {
        // ВНИМАНИЕ: recordsPerPage=_10 для dev (экономия GPT-бюджета).
        // Перед продакшн-релизом поднять до _100 — см. CLAUDE.md "Перед деплоем".
        private const string SearchUrlTemplate =
            "https://zakupki.gov.ru/epz/order/extendedsearch/results.html"
            + "?{0}&af=on&ca=on&pc=on&pa=on&recordsPerPage=_10"
            + "&sortBy=UPDATE_DATE&sortDirection=false";

        private readonly HttpClient _httpClient;
        private readonly AppDbContext _db;
        private readonly SearchCardParser _cardParser;
        private readonly HtmlParser _htmlParser;
        private readonly ILogger<SearchPagesJob> _logger;

        public SearchPagesJob(
            HttpClient httpClient,
            AppDbContext db,
            SearchCardParser cardParser,
            HtmlParser htmlParser,
            ILogger<SearchPagesJob> logger)
        {
            _httpClient = httpClient;
            _db = db;
            _cardParser = cardParser;
            _htmlParser = htmlParser;
            _logger = logger;
        }

        public async Task<List<Tender>> Run()
        {
            var all = new List<Tender>();
            all.AddRange(await FetchAndParse("fz44=on"));
            all.AddRange(await FetchAndParse("fz223=on"));

            if (all.Count == 0)
            {
                _logger.LogWarning("Search returned no tenders for both laws");
                return new List<Tender>();
            }

            var deduped = all.GroupBy(t => t.ExternalId).Select(g => g.First()).ToList();
            var incomingIds = deduped.Select(t => t.ExternalId).ToList();
            var existing = _db.Tenders
                .Where(t => incomingIds.Contains(t.ExternalId))
                .ToDictionary(t => t.ExternalId!);

            var newTenders = new List<Tender>();
            var updatedCount = 0;
            foreach (var t in deduped)
            {
                if (existing.TryGetValue(t.ExternalId!, out var existingTender))
                {
                    if (existingTender.RegionCode == null && t.RegionCode != null)
                    {
                        existingTender.RegionCode = t.RegionCode;
                        existingTender.Customer ??= new Customer();
                        existingTender.Customer.Region ??= t.Customer?.Region;
                        updatedCount++;
                    }

                    if (existingTender.RegionCode == null)
                    {
                        await TryEnrichDetails(existingTender);
                        if (existingTender.RegionCode != null) updatedCount++;
                    }

                    // Триггер для UpdateCheckJob: фиксируем что updatedAt сменился
                    if (t.UpdatedAt.HasValue &&
                        (existingTender.UpdatedAt == null || existingTender.UpdatedAt < t.UpdatedAt))
                    {
                        existingTender.UpdatedAt = t.UpdatedAt;
                        existingTender.Stage = t.Stage ?? existingTender.Stage;
                        updatedCount++;
                    }
                }
                else
                {
                    await TryEnrichDetails(t);
                    newTenders.Add(t);
                }
            }

            _db.Tenders.AddRange(newTenders);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Search-pages: {New} new, {Updated} updated", newTenders.Count, updatedCount);
            return newTenders;
        }

        private async Task<List<Tender>> FetchAndParse(string lawQuery)
        {
            var url = string.Format(SearchUrlTemplate, lawQuery);
            string html;
            try
            {
                html = await _httpClient.GetStringAsync(url);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to fetch search page ({LawQuery})", lawQuery);
                return new List<Tender>();
            }

            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            return _cardParser.ParseDocument(doc);
        }

        private async Task TryEnrichDetails(Tender tender)
        {
            if (string.IsNullOrWhiteSpace(tender.Url)) return;
            if (tender.Url.StartsWith('/'))
                tender.Url = "https://zakupki.gov.ru" + tender.Url;

            try
            {
                var html = await _httpClient.GetStringAsync(tender.Url);
                _htmlParser.EnrichTender(tender, html);
                await Task.Delay(250);
            }
            catch (Exception e)
            {
                _logger.LogDebug(e, "Detail HTML not ready for tender {ExternalId} ({Url})",
                    tender.ExternalId, tender.Url);
            }
        }
    }
}
