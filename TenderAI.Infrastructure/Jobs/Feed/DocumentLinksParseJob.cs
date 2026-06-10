using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

namespace TenderAI.Infrastructure.Jobs
{
    // Orchestrator: для свежих тендеров без списка документов в БД
    // дёргает страницу /documents.html → GoszakupkiParser.ExtractDocumentLinks → сохраняет в TenderDocuments.
    //
    // Архитектурно тонкий: HTTP + парсер (GoszakupkiParser) + repo (ITenderDocumentRepository).
    // Бизнес-логика парсинга — в GoszakupkiParser; персистенция — в repo. Job только связывает.
    public class DocumentLinksParseJob
    {
        private const int BatchSize = 30;
        private const int MaxAgeDays = 3;
        private const int DelayBetweenRequestsMs = 500;

        private readonly ILogger<DocumentLinksParseJob> _log;
        private readonly AppDbContext _db;
        private readonly HttpClient _http;
        private readonly GoszakupkiParser _parser;
        private readonly ITenderDocumentRepository _repo;
        private readonly IRawHtmlStore _rawHtmlStore;
        private readonly int _minProfitability;

        public DocumentLinksParseJob(
            ILogger<DocumentLinksParseJob> log,
            AppDbContext db,
            HttpClient http,
            GoszakupkiParser parser,
            ITenderDocumentRepository repo,
            IRawHtmlStore rawHtmlStore,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _http = http;
            _parser = parser;
            _repo = repo;
            _rawHtmlStore = rawHtmlStore;
            _minProfitability = config.GetValue<int?>("DeepAnalysis:MinProfitability") ?? 50;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 600)]
        public async Task Run()
        {
            var cutoff = DateTime.UtcNow.AddDays(-MaxAgeDays);
            var tenders = await _db.Tenders
                .Where(t => t.Url != null
                            && t.PublishedAt > cutoff
                            && !t.Documents.Any())
                .Take(BatchSize)
                .ToListAsync();

            if (tenders.Count == 0)
            {
                _log.LogInformation("Document-links: no tenders to process");
                return;
            }

            // PRO-статус проверяем один раз на весь батч, а не на каждый тендер.
            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));

            int withDocs = 0, fetchFailed = 0, requeuedDeepAnalysis = 0;
            foreach (var tender in tenders)
            {
                try
                {
                    var docsUrl = GoszakupkiParser.BuildDocumentsUrl(tender.Url!);
                    var html = await _http.GetStringAsync(docsUrl);
                    await _rawHtmlStore.SaveRecentAsync(new RawHtmlSnapshot(
                        Source: "document-links",
                        Url: docsUrl,
                        Html: html,
                        TenderId: tender.Id,
                        ExternalId: tender.ExternalId,
                        LawType: tender.LawType));

                    var links = _parser.ExtractDocumentLinks(html, tender.LawType);
                    if (links.Count == 0)
                    {
                        await _rawHtmlStore.SaveLowCoverageAsync(new RawHtmlSnapshot(
                            Source: "document-links",
                            Url: docsUrl,
                            Html: html,
                            TenderId: tender.Id,
                            ExternalId: tender.ExternalId,
                            LawType: tender.LawType,
                            Reason: "no-document-links"));
                    }

                    var entities = links.Select(l => new TenderDocument
                    {
                        Id = Guid.NewGuid(),
                        TenderId = tender.Id,
                        FileName = l.FileName,
                        OriginalUrl = l.Url,
                        ContentType = l.ContentType,
                        Section = l.Section,
                        Description = l.Description,
                        FetchedAt = DateTime.UtcNow,
                    });

                    await _repo.ReplaceForTenderAsync(tender.Id, entities);
                    if (links.Count > 0)
                    {
                        withDocs++;
                        if (hasActivePro && await RequeueSkippedDeepAnalysisAsync(tender.Id))
                            requeuedDeepAnalysis++;
                    }
                }
                catch (Exception e)
                {
                    fetchFailed++;
                    _log.LogWarning(e, "Failed to fetch documents for tender {Id} ({Url})",
                        tender.Id, tender.Url);
                }

                await Task.Delay(DelayBetweenRequestsMs);
            }

            _log.LogInformation(
                "Document-links: processed {Total}, with docs {WithDocs}, deep requeued {Requeued}",
                tenders.Count, withDocs, requeuedDeepAnalysis);
            _log.LogInformation(
                "ParseCoverage DocumentLinksParseJob: processed={Total}; parsed={Parsed}; documents={DocumentsFound}/{Parsed} ({DocumentsPct:0.0}%); fetchFailed={FetchFailed}; deepRequeued={Requeued}",
                tenders.Count,
                tenders.Count - fetchFailed,
                withDocs,
                tenders.Count - fetchFailed,
                ParseCoverage.Percent(withDocs, tenders.Count - fetchFailed),
                fetchFailed,
                requeuedDeepAnalysis);
        }

        // PRO-гейт проверяется в Run() один раз на батч — здесь только eligibility.
        private async Task<bool> RequeueSkippedDeepAnalysisAsync(Guid tenderId)
        {
            var eligible = await _db.TenderScores
                .Where(s => s.TenderId == tenderId
                    && s.DeepStatus == "skipped"
                    && s.Profitability >= _minProfitability)
                .WhereTenderActiveForDeepAnalysis(DateTime.UtcNow)
                .AnyAsync();

            if (!eligible) return false;

            string jobId;
            try
            {
                jobId = BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(tenderId, true));
            }
            catch (Exception e)
            {
                _log.LogWarning(e,
                    "Document-links: failed to requeue deep analysis for tender {Id}",
                    tenderId);
                return false;
            }

            try
            {
                await _db.TenderScores
                    .Where(s => s.TenderId == tenderId && s.DeepStatus == "skipped")
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeepStatus, "pending"));
            }
            catch (Exception e)
            {
                _log.LogWarning(e,
                    "Document-links: deep analysis job {JobId} enqueued, but failed to mark tender {Id} as pending",
                    jobId, tenderId);
            }

            _log.LogInformation(
                "Document-links: documents appeared for skipped tender {Id}, deep analysis job {JobId} requeued",
                tenderId, jobId);

            return true;
        }
    }
}
