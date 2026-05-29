using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Services;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

[ApiController]
[Route("api/_debug/html")]
public class HtmlDebugController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<HtmlDebugController> _log;
    private readonly GoszakupkiParser _parser;
    private readonly IConfiguration _config;

    public HtmlDebugController(
        IWebHostEnvironment env,
        ILogger<HtmlDebugController> log,
        GoszakupkiParser parser,
        IConfiguration config)
    {
        _env = env;
        _log = log;
        _parser = parser;
        _config = config;
    }

    // GET /api/_debug/html/extract-updated?file=info_223
    // Читает /tmp/{file}.html, прогоняет GoszakupkiParser.ExtractUpdatedAt, возвращает дату
    [HttpGet("extract-updated")]
    public IActionResult ExtractUpdated([FromQuery] string file)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(file) || file.Contains('/') || file.Contains('\\') || file.Contains(".."))
            return BadRequest(new { error = "invalid file" });

        var path = $"/tmp/{file}.html";
        if (!System.IO.File.Exists(path)) return NotFound(new { error = $"{path} not found" });

        var html = System.IO.File.ReadAllText(path);
        var updatedAt = _parser.ExtractUpdatedAt(html);
        return Ok(new { file, updatedAt });
    }

    // GET /api/_debug/html/extract-lots?file=lots_223&lawType=223-ФЗ
    // Читает /tmp/{file}.html, прогоняет GoszakupkiParser.ExtractLots, возвращает список лотов.
    // Для теста используется синтетический Tender с фиктивными Id/Title/Price.
    [HttpGet("extract-lots")]
    public IActionResult ExtractLots([FromQuery] string file, [FromQuery] string lawType)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(file) || file.Contains('/') || file.Contains('\\') || file.Contains(".."))
            return BadRequest(new { error = "invalid file" });

        var path = $"/tmp/{file}.html";
        if (!System.IO.File.Exists(path)) return NotFound(new { error = $"{path} not found" });

        var html = System.IO.File.ReadAllText(path);
        var fakeTender = new Tender
        {
            Id = Guid.NewGuid(),
            ExternalId = "debug",
            LawType = lawType,
            Title = "Debug tender",
            ContractPrice = new ContractPrice { StartPrice = 100m, Currency = "РОССИЙСКИЙ РУБЛЬ" }
        };
        var lots = _parser.ExtractLots(fakeTender, html);
        return Ok(new { count = lots.Count, lots });
    }

    // GET /api/_debug/html/extract-docs?file=zakupki_223&lawType=223-ФЗ
    // Читает /tmp/{file}.html, прогоняет через ExtractDocumentLinks, возвращает список
    [HttpGet("extract-docs")]
    public IActionResult ExtractDocs([FromQuery] string file, [FromQuery] string lawType)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(file) || file.Contains('/') || file.Contains('\\') || file.Contains(".."))
            return BadRequest(new { error = "invalid file" });

        var path = $"/tmp/{file}.html";
        if (!System.IO.File.Exists(path)) return NotFound(new { error = $"{path} not found" });

        var html = System.IO.File.ReadAllText(path);
        var links = _parser.ExtractDocumentLinks(html, lawType);
        return Ok(new { count = links.Count, links });
    }

    // GET /api/_debug/html/parser-snapshots?parser=GoszakupkiParser&take=20
    // Показывает последние HTML-снимки parser-health. Только dev.
    [HttpGet("parser-snapshots")]
    public IActionResult ListParserSnapshots([FromQuery] string? parser, [FromQuery] int take = 20)
    {
        if (!_env.IsDevelopment()) return NotFound();
        take = Math.Clamp(take, 1, 100);

        var root = ParserSnapshotRoot();
        if (!Directory.Exists(root)) return Ok(new { root, snapshots = Array.Empty<object>() });

        var dirs = string.IsNullOrWhiteSpace(parser)
            ? Directory.GetDirectories(root)
            : [Path.Combine(root, SanitizePathSegment(parser))];

        // Отдаём только parser+file (относительные имена), не f.FullName —
        // абсолютный путь хоста наружу засвечивать незачем даже в dev.
        var snapshots = dirs
            .Where(Directory.Exists)
            .SelectMany(d => new DirectoryInfo(d).GetFiles("*.html"))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Take(take)
            .Select(f => new
            {
                parser = f.Directory?.Name,
                file = f.Name,
                metaFile = Path.ChangeExtension(f.Name, ".json"),
                savedAtUtc = f.LastWriteTimeUtc,
                bytes = f.Length
            })
            .ToList();

        return Ok(new { snapshots });
    }

    // GET /api/_debug/html/parser-snapshot?parser=...&file=...
    // Возвращает сохранённый HTML-снимок. Нужен чтобы быстро воспроизвести
    // поломку селектора без нового запроса к zakupki.
    [HttpGet("parser-snapshot")]
    public async Task<IActionResult> ReadParserSnapshot([FromQuery] string parser, [FromQuery] string file)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(parser) || string.IsNullOrWhiteSpace(file))
            return BadRequest(new { error = "parser and file required" });
        if (!file.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "only .html snapshots are supported" });

        var path = Path.Combine(ParserSnapshotRoot(), SanitizePathSegment(parser), SanitizePathSegment(file));
        if (!System.IO.File.Exists(path)) return NotFound(new { error = $"{path} not found" });

        var html = await System.IO.File.ReadAllTextAsync(path);
        return Content(html, "text/html; charset=utf-8");
    }

    // GET /api/_debug/html/fetch?url=...&saveAs=zakupki_223
    // Качает страницу с zakupki и сохраняет в /tmp/{saveAs}.html
    [HttpGet("fetch")]
    public async Task<IActionResult> Fetch([FromQuery] string url, [FromQuery] string saveAs, CancellationToken ct)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(saveAs))
            return BadRequest(new { error = "url and saveAs required" });

        // saveAs — простое имя без слэшей чтоб не вырваться из /tmp
        if (saveAs.Contains('/') || saveAs.Contains('\\') || saveAs.Contains(".."))
            return BadRequest(new { error = "invalid saveAs" });

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

            var html = await http.GetStringAsync(url, ct);
            var path = $"/tmp/{saveAs}.html";
            await System.IO.File.WriteAllTextAsync(path, html, ct);

            return Ok(new { path, length = html.Length, url });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "fetch-html failed for {Url}", url);
            return StatusCode(500, new { error = ex.Message, type = ex.GetType().Name });
        }
    }

    private string ParserSnapshotRoot()
    {
        return _config.GetValue<string?>("ParserHealth:SnapshotRootPath")
            ?? Path.Combine(Path.GetTempPath(), "tenderai-parser-snapshots");
    }

    private static string SanitizePathSegment(string value)
    {
        var fileName = Path.GetFileName(value);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains(".."))
            return "invalid";
        return fileName;
    }

    // POST /api/_debug/html/download-and-extract?file=zakupki_223&lawType=223-ФЗ&take=2
    // End-to-end: читает локальный HTML → извлекает ссылки → скачивает первые N файлов в S3 →
    // извлекает текст → возвращает сводку (preview первых 500 символов каждого файла).
    [HttpPost("download-and-extract")]
    public async Task<IActionResult> DownloadAndExtract(
        [FromQuery] string file,
        [FromQuery] string lawType,
        [FromQuery] int take,
        [FromServices] IDocumentDownloader downloader,
        [FromServices] IDocumentTextExtractor extractor,
        [FromServices] IAttachmentStorage storage,
        CancellationToken ct)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(file) || file.Contains('/') || file.Contains('\\') || file.Contains(".."))
            return BadRequest(new { error = "invalid file" });
        if (take <= 0 || take > 5) take = 2;

        var path = $"/tmp/{file}.html";
        if (!System.IO.File.Exists(path)) return NotFound(new { error = $"{path} not found" });

        var html = await System.IO.File.ReadAllTextAsync(path, ct);
        var links = _parser.ExtractDocumentLinks(html, lawType);
        var picked = links.Take(take).ToList();

        var fakeTenderId = Guid.NewGuid();
        var results = new List<object>();
        var hashes = new List<string>();

        foreach (var link in picked)
        {
            var dl = await downloader.DownloadAndStoreAsync(link.Url, fakeTenderId, link.FileName, link.ContentType, ct);
            if (dl == null)
            {
                results.Add(new { link.FileName, status = "download_failed" });
                continue;
            }
            hashes.Add(dl.FileHash);

            byte[] bytes;
            using (var s = await storage.DownloadAsync(dl.S3Key, ct))
            using (var ms = new MemoryStream())
            {
                await s.CopyToAsync(ms, ct);
                bytes = ms.ToArray();
            }

            var ext = extractor.Extract(bytes, dl.FileName);

            await storage.DeleteAsync(dl.S3Key, ct);

            results.Add(new
            {
                link.FileName,
                link.Section,
                link.Description,
                fileSize = dl.FileSize,
                contentType = dl.ContentType,
                fileHash = dl.FileHash,
                pageCount = ext.PageCount,
                ocrNeeded = ext.OcrNeeded,
                skipped = ext.Skipped,
                skipReason = ext.SkipReason,
                textLength = ext.Text.Length,
                textPreview = ext.Text.Length > 500 ? ext.Text[..500] + "..." : ext.Text
            });
        }

        var fingerprint = hashes.Count > 0
            ? AttachmentsFingerprintCalculator.Compute(hashes)
            : null;

        return Ok(new
        {
            totalLinks = links.Count,
            processed = picked.Count,
            fingerprint,
            results
        });
    }

    // POST /api/_debug/html/deep-analyze?file=zakupki_223&lawType=223-ФЗ&take=5
    // End-to-end анализ: HTML → ссылки → скачка N файлов → извлечение текста →
    // TenderAnalysisGptService.DeepAnalyze → возврат полного DeepAnalysisDTO. Используется
    // фиктивный Tender с минимальными полями.
    [HttpPost("deep-analyze")]
    public async Task<IActionResult> DeepAnalyze(
        [FromQuery] string file,
        [FromQuery] string lawType,
        [FromQuery] int take,
        [FromQuery] string? title,
        [FromQuery] string? customer,
        [FromServices] IDocumentDownloader downloader,
        [FromServices] IDocumentTextExtractor extractor,
        [FromServices] IAttachmentStorage storage,
        [FromServices] TenderAnalysisGptService gpt,
        CancellationToken ct)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (string.IsNullOrWhiteSpace(file) || file.Contains('/') || file.Contains('\\') || file.Contains(".."))
            return BadRequest(new { error = "invalid file" });
        if (take <= 0 || take > 10) take = 5;

        var path = $"/tmp/{file}.html";
        if (!System.IO.File.Exists(path)) return NotFound(new { error = $"{path} not found" });

        var html = await System.IO.File.ReadAllTextAsync(path, ct);
        var links = _parser.ExtractDocumentLinks(html, lawType);
        var picked = links.Take(take).ToList();

        var fakeTenderId = Guid.NewGuid();
        var combined = new System.Text.StringBuilder();
        var stats = new List<object>();

        foreach (var link in picked)
        {
            var dl = await downloader.DownloadAndStoreAsync(link.Url, fakeTenderId, link.FileName, link.ContentType, ct);
            if (dl == null)
            {
                stats.Add(new { link.FileName, status = "download_failed" });
                continue;
            }

            byte[] bytes;
            using (var s = await storage.DownloadAsync(dl.S3Key, ct))
            using (var ms = new MemoryStream())
            {
                await s.CopyToAsync(ms, ct);
                bytes = ms.ToArray();
            }

            var extResult = extractor.Extract(bytes, dl.FileName);
            await storage.DeleteAsync(dl.S3Key, ct);

            stats.Add(new
            {
                link.FileName,
                link.Section,
                link.Description,
                ext = extResult.Skipped ? "skipped" : (extResult.OcrNeeded ? "ocr_needed" : "ok"),
                chars = extResult.Text.Length
            });

            if (!string.IsNullOrWhiteSpace(extResult.Text))
            {
                combined.AppendLine($"### {link.Section ?? "—"} / {link.FileName}");
                if (!string.IsNullOrEmpty(link.Description))
                    combined.AppendLine($"({link.Description})");
                combined.AppendLine(extResult.Text);
                combined.AppendLine();
            }
        }

        // Лимит итогового текста — 200k символов с обрезанием с конца
        var documentsText = combined.ToString();
        const int maxChars = 200_000;
        if (documentsText.Length > maxChars)
            documentsText = documentsText[..maxChars];

        // Фиктивный Tender для теста — реальные данные подсунем из query params если переданы
        var tender = new Tender
        {
            Id = fakeTenderId,
            ExternalId = "debug",
            Title = title ?? "Test tender",
            LawType = lawType,
            Customer = new Customer { Organization = customer }
        };

        var analysis = await gpt.DeepAnalyze(tender, documentsText);
        if (analysis != null) DeepAnalysisAggregator.FillAggregates(analysis);

        return Ok(new
        {
            documentsBytes = combined.Length,
            documentsChars = documentsText.Length,
            stats,
            analysis
        });
    }
}
