using System.Text.RegularExpressions;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring job (раз в 10 минут): обходит тендеры у которых ещё нет ни одного лота
    // и парсит их.
    //  - 223-ФЗ: качает lot-list.html → HtmlParser.ExtractLots
    //  - 44-ФЗ:  синтезирует один лот из метаданных Tender (без HTTP-запроса)
    public class LotsParseJob
    {
        private readonly ILogger<LotsParseJob> _log;
        private readonly AppDbContext _db;
        private readonly HttpClient _http;
        private readonly HtmlParser _parser;
        private readonly int _batchSize;
        private readonly int _maxTenderAgeDays;
        private readonly int _delayBetweenRequestsMs;

        public LotsParseJob(
            ILogger<LotsParseJob> log,
            AppDbContext db,
            HttpClient http,
            HtmlParser parser,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _http = http;
            _parser = parser;
            _batchSize = config.GetValue<int?>("LotsParse:BatchSize") ?? 30;
            _maxTenderAgeDays = config.GetValue<int?>("LotsParse:MaxTenderAgeDays") ?? 30;
            _delayBetweenRequestsMs = config.GetValue<int?>("LotsParse:DelayBetweenRequestsMs") ?? 500;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1200)]
        public async Task Run()
        {
            var ageCutoff = DateTime.UtcNow.AddDays(-_maxTenderAgeDays);

            // Тендеры без лотов, со свежей датой и URL.
            // Используем !TenderLots.Any(...) — EF транслирует в NOT EXISTS.
            var candidates = await _db.Tenders
                .Where(t => t.Url != null
                            && t.PublishedAt > ageCutoff
                            && !_db.TenderLots.Any(l => l.TenderId == t.Id))
                .OrderByDescending(t => t.PublishedAt)
                .Take(_batchSize)
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.Url,
                    t.LawType,
                    StartPrice = t.ContractPrice != null ? t.ContractPrice.StartPrice : null,
                    Currency = t.ContractPrice != null ? t.ContractPrice.Currency : null
                })
                .ToListAsync();

            if (candidates.Count == 0)
            {
                _log.LogDebug("LotsParseJob: nothing to parse");
                return;
            }

            int parsed223 = 0, synth44 = 0, fetchFailed = 0, noLots = 0;

            foreach (var c in candidates)
            {
                try
                {
                    // Собираем минимальный Tender чтобы передать в HtmlParser.ExtractLots.
                    // Полный entity подгружать не надо — парсеру нужны Id/LawType/Title/Price.
                    var stub = new Core.Entities.Tender
                    {
                        Id = c.Id,
                        ExternalId = "",
                        LawType = c.LawType,
                        Title = c.Title,
                        Url = c.Url,
                        ContractPrice = new Core.Entities.ContractPrice
                        {
                            StartPrice = c.StartPrice,
                            Currency = c.Currency ?? "РОССИЙСКИЙ РУБЛЬ"
                        }
                    };

                    List<Core.Entities.TenderLot> lots;
                    if (c.LawType == "223-ФЗ")
                    {
                        string html;
                        try
                        {
                            var lotListUrl = BuildLotListUrl(c.Url!);
                            html = await _http.GetStringAsync(lotListUrl);
                        }
                        catch (Exception ex)
                        {
                            fetchFailed++;
                            _log.LogWarning(ex, "LotsParseJob: fetch failed for {Url}", c.Url);
                            continue;
                        }

                        lots = _parser.ExtractLots(stub, html);
                        if (lots.Count == 0) { noLots++; continue; }
                        parsed223++;
                    }
                    else
                    {
                        // 44-ФЗ: синтезируем один лот без HTTP-запроса
                        lots = _parser.ExtractLots(stub, html: string.Empty);
                        synth44++;
                    }

                    _db.TenderLots.AddRange(lots);
                    await _db.SaveChangesAsync();
                }
                finally
                {
                    if (c.LawType == "223-ФЗ" && _delayBetweenRequestsMs > 0)
                        await Task.Delay(_delayBetweenRequestsMs);
                }
            }

            _log.LogInformation(
                "LotsParseJob: scanned {N} — parsed223={P}, synth44={S}, fetchFailed={Fail}, noLots={NoLots}",
                candidates.Count, parsed223, synth44, fetchFailed, noLots);
        }

        // Tender.Url типично: /epz/order/notice/notice223/view/common-info.html?noticeInfoId=X
        //   → /epz/order/notice/notice223/lot-list.html?noticeInfoId=X
        // (lot-list лежит на верхнем уровне, без /view/)
        private static string BuildLotListUrl(string baseUrl)
        {
            var withLotList = Regex.Replace(baseUrl, @"/[\w-]+\.html(?=(\?|$))", "/lot-list.html");
            return withLotList.Replace("/view/", "/");
        }
    }
}
