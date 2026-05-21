using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using TenderAI.Infrastructure.ExternalServices;

namespace TenderAI.Infrastructure.Jobs
{
    // Orchestrator: для свежих тендеров без списка документов в БД
    // дёргает страницу /documents.html → HtmlParser.ExtractDocumentLinks → сохраняет в TenderDocuments.
    //
    // Архитектурно тонкий: HTTP + парсер (HtmlParser) + repo (ITenderDocumentRepository).
    // Бизнес-логика парсинга — в HtmlParser; персистенция — в repo. Job только связывает.
    public class DocumentLinksParseJob
    {
        private const int BatchSize = 30;
        private const int MaxAgeDays = 3;
        private const int DelayBetweenRequestsMs = 500;

        private readonly ILogger<DocumentLinksParseJob> _log;
        private readonly AppDbContext _db;
        private readonly HttpClient _http;
        private readonly HtmlParser _parser;
        private readonly ITenderDocumentRepository _repo;
        private readonly int _minProfitability;

        public DocumentLinksParseJob(
            ILogger<DocumentLinksParseJob> log,
            AppDbContext db,
            HttpClient http,
            HtmlParser parser,
            ITenderDocumentRepository repo,
            IConfiguration config)
        {
            _log = log;
            _db = db;
            _http = http;
            _parser = parser;
            _repo = repo;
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

            int withDocs = 0, requeuedDeepAnalysis = 0;
            foreach (var tender in tenders)
            {
                try
                {
                    var docsUrl = HtmlParser.BuildDocumentsUrl(tender.Url!);
                    var html = await _http.GetStringAsync(docsUrl);
                    var links = _parser.ExtractDocumentLinks(html, tender.LawType);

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
                        if (await RequeueSkippedDeepAnalysisAsync(tender.Id))
                            requeuedDeepAnalysis++;
                    }
                }
                catch (Exception e)
                {
                    _log.LogWarning(e, "Failed to fetch documents for tender {Id} ({Url})",
                        tender.Id, tender.Url);
                }

                await Task.Delay(DelayBetweenRequestsMs);
            }

            _log.LogInformation(
                "Document-links: processed {Total}, with docs {WithDocs}, deep requeued {Requeued}",
                tenders.Count, withDocs, requeuedDeepAnalysis);
        }

        private async Task<bool> RequeueSkippedDeepAnalysisAsync(Guid tenderId)
        {
            var hasActivePro = await _db.Users.AnyAsync(u =>
                u.IsPro && (u.ProExpiresAt == null || u.ProExpiresAt > DateTime.UtcNow));

            if (!hasActivePro) return false;

            var eligible = await _db.TenderScores.AnyAsync(s =>
                s.TenderId == tenderId
                && s.DeepStatus == "skipped"
                && s.Profitability >= _minProfitability);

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
