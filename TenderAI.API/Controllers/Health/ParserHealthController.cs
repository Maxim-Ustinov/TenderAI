using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

[ApiController]
[Authorize]
[Route("api/admin/parser-health")]
public class ParserHealthController : ControllerBase
{
    private readonly IParserHealthMonitor _monitor;
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public ParserHealthController(
        IParserHealthMonitor monitor,
        AppDbContext db,
        IConfiguration config)
    {
        _monitor = monitor;
        _db = db;
        _config = config;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int take = 50)
    {
        if (!IsAdmin())
            return Forbid();

        take = Math.Clamp(take, 1, 200);
        var samples = await _db.ParserHealthSamples
            .AsNoTracking()
            .OrderByDescending(s => s.WindowEnd)
            .Take(take)
            .ToListAsync();

        return Ok(new
        {
            current = _monitor.GetSnapshots(),
            samples
        });
    }

    private bool IsAdmin()
    {
        var email = User.FindFirst("email")?.Value;
        if (string.IsNullOrWhiteSpace(email))
            return false;

        // AdminEmails — comma/semicolon/space-separated. Если не задано,
        // fallback на AlertEmail (тот же админ обычно). Без конфига — никто не админ.
        var configured = _config["ParserHealth:AdminEmails"]
            ?? _config["ParserHealth:AlertEmail"];
        if (string.IsNullOrWhiteSpace(configured))
            return false;

        var emails = configured
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.ToLowerInvariant())
            .ToHashSet();

        return emails.Contains(email.ToLowerInvariant());
    }
}
