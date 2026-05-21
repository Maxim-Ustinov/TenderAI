using TenderAI.Core.Entities;
using TenderAI.Core.Services;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using TenderAI.Core.DTOs;

namespace TenderAI.Infrastructure.Jobs
{
    public class NotificationJob
    {
        private readonly ILogger<NotificationJob> _logger;
        private readonly AppDbContext _db;
        public NotificationJob(ILogger<NotificationJob> logger, AppDbContext db)
        {
            _logger = logger;
            _db = db;
        }
        [DisableConcurrentExecution(timeoutInSeconds: 300)]
        public async Task Run()
        {
            var activeProfiles = await _db.SearchProfiles
                .Include(p => p.User)
                .Where(p => p.IsActive == true
                && p.NotificationsEnabled == true
                && p.User != null
                && p.User.IsPro
                && (p.User.ProExpiresAt == null || p.User.ProExpiresAt > DateTime.UtcNow))
                .ToListAsync();

            if (!activeProfiles.Any())
            {
                _logger.LogInformation("No active profiles - skipping");
                return;
            }
            
            var allTenders = await _db.Tenders.ToListAsync();

            var existingAlerts = await _db.Alerts
                .Select(a => new { a.UserId, a.TenderId})
                .ToListAsync();
            var alertsSet = existingAlerts.Select(a => (a.UserId, a.TenderId)).ToHashSet();

            var newAlerts = new List<Alert>();
            foreach (var profile in activeProfiles)
            {
                    var parsed = JsonSerializer.Deserialize<ParsedSearchParams>(
                        profile.ParsedParams!,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true});
                    if (parsed == null) continue;

                    var matching = TenderService.ApplyFilters(allTenders.AsQueryable(), parsed).ToList();
                    foreach (var tender in matching)
                {
                    var key = (profile.UserId, tender.Id);
                    if (alertsSet.Contains(key)) continue;

                    newAlerts.Add(new Alert
                    {
                        Id = Guid.NewGuid(),
                        UserId = profile.UserId,
                        TenderId = tender.Id,
                        SentAt = DateTime.UtcNow
                    });
                    alertsSet.Add(key);
                }
            }
            _db.Alerts.AddRange(newAlerts);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Created {Count} new alerts for {Profiles} profiles", newAlerts.Count, activeProfiles.Count);
        }
    }
}
