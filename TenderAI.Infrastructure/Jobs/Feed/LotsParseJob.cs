using System.Text.RegularExpressions;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring job (раз в 10 минут): обходит тендеры у которых ещё нет ни одного лота
    // и парсит их.
    //  - 223-ФЗ: качает lot-list.html → GoszakupkiParser.ExtractLots
    //  - 44-ФЗ:  качает common-info.html → синтезирует один лот + строки объекта закупки
    public class LotsParseJob
    {
        private readonly ILogger<LotsParseJob> _log;
        private readonly AppDbContext _db;
        private readonly HttpClient _http;
        private readonly GoszakupkiParser _parser;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly int _batchSize;
        private readonly int _maxTenderAgeDays;
        private readonly int _delayBetweenRequestsMs;

        public LotsParseJob(
            ILogger<LotsParseJob> log,
            AppDbContext db,
            HttpClient http,
            GoszakupkiParser parser,
            IRawHtmlStore rawHtmlStore,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _http = http;
            _parser = parser;
            _rawHtmlStore = rawHtmlStore;
            _batchSize = config.GetValue<int?>("LotsParse:BatchSize") ?? 30;
            _maxTenderAgeDays = config.GetValue<int?>("LotsParse:MaxTenderAgeDays") ?? 30;
            _delayBetweenRequestsMs = config.GetValue<int?>("LotsParse:DelayBetweenRequestsMs") ?? 500;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 1200)]
        public async Task Run()
        {
            var ageCutoff = DateTime.UtcNow.AddDays(-_maxTenderAgeDays);

            // Берём тендеры, которые джоб ещё ни разу не обрабатывал
            // (LotsParsedAt == null), со свежей датой и URL.
            // После обработки тендер получает LotsParsedAt — даже если лоты не
            // извлеклись (непарсящийся шаблон) — поэтому он больше не попадёт
            // в выборку и не будет перепарситься бесконечно.
            // Backfill старых синтетических 44-ФЗ лотов без PurchaseObjects
            // покрывается тем же условием: до первой обработки LotsParsedAt у них null.
            var candidates = await _db.Tenders
                .Where(t => t.Url != null
                            && t.PublishedAt > ageCutoff
                            && t.LotsParsedAt == null)
                .OrderByDescending(t => t.PublishedAt)
                .Take(_batchSize)
                .Select(t => new
                {
                    t.Id,
                    t.ExternalId,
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

            int parsed223 = 0, synth44 = 0, fetchFailed = 0, noLots = 0, failed = 0;
            int lotsFound = 0, purchaseObjectsFound = 0;

            foreach (var c in candidates)
            {
                var fetchedRemotePage = false;

                // Каждый тендер обрабатываем независимо. Сбрасываем трекер
                // изменений: если на прошлом тендере SaveChanges упал, его
                // незавершённые сущности не должны утянуть за собой следующий.
                _db.ChangeTracker.Clear();

                try
                {
                    // Собираем минимальный Tender чтобы передать в GoszakupkiParser.ExtractLots.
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
                        var lotListUrl = BuildLotListUrl(c.Url!);
                        try
                        {
                            html = await _http.GetStringAsync(lotListUrl);
                            fetchedRemotePage = true;
                            await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                                Source: "lots-parse-223",
                                Url: lotListUrl,
                                Html: html,
                                TenderId: c.Id,
                                ExternalId: c.ExternalId,
                                LawType: c.LawType));
                        }
                        catch (Exception ex)
                        {
                            fetchFailed++;
                            _log.LogWarning(ex, "LotsParseJob: fetch failed for {Url}", c.Url);
                            continue;
                        }

                        lots = _parser.ExtractLots(stub, html);
                        if (lots.Count == 0)
                        {
                            noLots++;
                            await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                                Source: "lots-parse-223",
                                Url: lotListUrl,
                                Html: html,
                                TenderId: c.Id,
                                ExternalId: c.ExternalId,
                                LawType: c.LawType,
                                Reason: "no-lots"));
                            continue;
                        }
                        parsed223++;
                    }
                    else
                    {
                        string html;
                        var commonInfoUrl = BuildCommonInfoUrl(c.Url!);
                        try
                        {
                            html = await _http.GetStringAsync(commonInfoUrl);
                            fetchedRemotePage = true;
                            await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                                Source: "lots-parse-44",
                                Url: commonInfoUrl,
                                Html: html,
                                TenderId: c.Id,
                                ExternalId: c.ExternalId,
                                LawType: c.LawType));
                        }
                        catch (Exception ex)
                        {
                            fetchFailed++;
                            _log.LogWarning(ex, "LotsParseJob: common-info fetch failed for {Url}", c.Url);
                            continue;
                        }

                        // 44-ФЗ: синтезируем один лот и наполняем PurchaseObjects из common-info.
                        lots = _parser.ExtractLots(stub, html);
                        if (!lots.Any(l => l.PurchaseObjects.Count > 0))
                        {
                            await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                                Source: "lots-parse-44",
                                Url: commonInfoUrl,
                                Html: html,
                                TenderId: c.Id,
                                ExternalId: c.ExternalId,
                                LawType: c.LawType,
                                Reason: "no-purchase-objects"));
                        }
                        synth44++;
                    }

                    if (lots.Count > 0) lotsFound++;
                    if (lots.Any(l => l.PurchaseObjects.Count > 0)) purchaseObjectsFound++;

                    var existingLots = await _db.TenderLots
                        .Include(l => l.PurchaseObjects)
                        .Where(l => l.TenderId == c.Id)
                        .OrderBy(l => l.LotNumber)
                        .ToListAsync();

                    if (existingLots.Count == 0)
                    {
                        _db.TenderLots.AddRange(lots);
                    }
                    else if (c.LawType != "223-ФЗ")
                    {
                        MergePurchaseObjectsIntoExisting44Lot(existingLots[0], lots.FirstOrDefault());
                    }

                    await _db.SaveChangesAsync();

                    // Помечаем тендер обработанным. Ставим LotsParsedAt всегда,
                    // когда дошли сюда — в т.ч. если лоты/объекты не извлеклись:
                    // непарсящийся шаблон не должен перечитываться вечно.
                    // Fetch-ошибки и пустой lot-list 223-ФЗ сюда не доходят
                    // (continue выше) — они корректно ретраятся на след. тике.
                    await _db.Tenders
                        .Where(t => t.Id == c.Id)
                        .ExecuteUpdateAsync(s =>
                            s.SetProperty(x => x.LotsParsedAt, DateTime.UtcNow));
                }
                catch (Exception ex)
                {
                    // Ошибка парсинга/чтения/записи одного тендера не должна
                    // ронять весь батч. Логируем и идём дальше. LotsParsedAt
                    // не проставлен — тендер попадёт в выборку на след. тике.
                    failed++;
                    _log.LogWarning(ex,
                        "LotsParseJob: failed to process tender {Id} ({Url})",
                        c.Id, c.Url);
                }
                finally
                {
                    if (fetchedRemotePage && _delayBetweenRequestsMs > 0)
                        await Task.Delay(_delayBetweenRequestsMs);
                }
            }

            _log.LogInformation(
                "LotsParseJob: scanned {N} — parsed223={P}, synth44={S}, fetchFailed={Fail}, noLots={NoLots}, failed={Failed}",
                candidates.Count, parsed223, synth44, fetchFailed, noLots, failed);
            _log.LogInformation(
                "ParseCoverage LotsParseJob: processed={Total}; parsed={Parsed}; lots={LotsFound}/{Parsed} ({LotsPct:0.0}%); purchaseObjects={PurchaseObjectsFound}/{Parsed} ({PurchaseObjectsPct:0.0}%); fetchFailed={FetchFailed}; noLots={NoLots}; failed={Failed}",
                candidates.Count,
                candidates.Count - fetchFailed - failed,
                lotsFound,
                candidates.Count - fetchFailed - failed,
                ParseCoverage.Percent(lotsFound, candidates.Count - fetchFailed - failed),
                purchaseObjectsFound,
                candidates.Count - fetchFailed - failed,
                ParseCoverage.Percent(purchaseObjectsFound, candidates.Count - fetchFailed - failed),
                fetchFailed,
                noLots,
                failed);
        }

        // Tender.Url типично: /epz/order/notice/notice223/view/common-info.html?noticeInfoId=X
        //   → /epz/order/notice/notice223/lot-list.html?noticeInfoId=X
        // (lot-list лежит на верхнем уровне, без /view/)
        private static string BuildLotListUrl(string baseUrl)
        {
            var withLotList = Regex.Replace(baseUrl, @"/[\w-]+\.html(?=(\?|$))", "/lot-list.html");
            return withLotList.Replace("/view/", "/");
        }

        // Tender.Url обычно уже common-info.html. Но если когда-нибудь попадёт ссылка
        // на documents.html / notice.html / другой tab, нормализуем её к common-info.
        private static string BuildCommonInfoUrl(string baseUrl)
        {
            return Regex.Replace(baseUrl, @"/[\w-]+\.html(?=(\?|$))", "/common-info.html");
        }

        private static void MergePurchaseObjectsIntoExisting44Lot(
            Core.Entities.TenderLot existing,
            Core.Entities.TenderLot? parsed)
        {
            if (parsed == null || parsed.PurchaseObjects.Count == 0) return;
            if (existing.PurchaseObjects.Count > 0) return;

            existing.OkpdCode = parsed.OkpdCode ?? existing.OkpdCode;
            existing.OkpdDescription = parsed.OkpdDescription ?? existing.OkpdDescription;
            existing.Unit = parsed.Unit ?? existing.Unit;
            existing.Quantity = parsed.Quantity ?? existing.Quantity;
            existing.PricePerUnit = parsed.PricePerUnit ?? existing.PricePerUnit;
            existing.DetailedDescription = parsed.DetailedDescription ?? existing.DetailedDescription;
            existing.HasNationalRegime = parsed.HasNationalRegime ?? existing.HasNationalRegime;
            existing.UpdatedAt = DateTime.UtcNow;

            if (!string.IsNullOrEmpty(parsed.Title))
                existing.Title = parsed.Title;

            foreach (var purchaseObject in parsed.PurchaseObjects)
            {
                purchaseObject.TenderId = existing.TenderId;
                purchaseObject.TenderLotId = existing.Id;
                existing.PurchaseObjects.Add(purchaseObject);
            }
        }
    }
}
