using Microsoft.AspNetCore.Mvc;
using System.Text;
using TenderAI.Core.Interfaces;

[ApiController]
[Route("api/_debug/s3")]
public class S3DebugController : ControllerBase
{
    private readonly IAttachmentStorage _storage;
    private readonly ILogger<S3DebugController> _log;

    public S3DebugController(IAttachmentStorage storage, ILogger<S3DebugController> log)
    {
        _storage = storage;
        _log = log;
    }

    // POST /api/_debug/s3/roundtrip
    // Загружает "hello.txt" с текстом, скачивает обратно, удаляет. Проверка credentials.
    [HttpPost("roundtrip")]
    public async Task<IActionResult> Roundtrip(CancellationToken ct)
    {
        if (!HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment())
            return NotFound();

        var key = $"debug/roundtrip-{Guid.NewGuid():N}.txt";
        var payload = $"hello from TenderAI at {DateTime.UtcNow:O}";
        var bytes = Encoding.UTF8.GetBytes(payload);

        try
        {
            using (var ms = new MemoryStream(bytes))
                await _storage.UploadAsync(ms, key, "text/plain", ct);

            string downloaded;
            using (var stream = await _storage.DownloadAsync(key, ct))
            using (var reader = new StreamReader(stream))
                downloaded = await reader.ReadToEndAsync(ct);

            var existsBefore = await _storage.ExistsAsync(key, ct);
            await _storage.DeleteAsync(key, ct);
            var existsAfter = await _storage.ExistsAsync(key, ct);

            return Ok(new
            {
                ok = true,
                key,
                uploaded = payload,
                downloaded,
                roundtripMatched = payload == downloaded,
                existsBefore,
                existsAfter
            });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "S3 roundtrip failed");
            return StatusCode(500, new { ok = false, error = ex.Message, type = ex.GetType().Name });
        }
    }
}
