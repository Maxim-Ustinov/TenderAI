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
        private readonly IPushSender _pushSender;
        public NotificationJob(ILogger<NotificationJob> logger, AppDbContext db, IPushSender pushSender)
        {
            _logger = logger;
            _db = db;
            _pushSender = pushSender;
        }
        [DisableConcurrentExecution(timeoutInSeconds: 300)]
        public async Task Run()
        {
            var activeProfiles = await _db.SearchProfiles
                .Include(p => p.User)
                .Where(p => p.IsActive == true
                && p.NotificationsEnabled == true
                && p.User != null)
                .ToListAsync();

            var disabledExtras = 0;
            activeProfiles = activeProfiles
                .GroupBy(p => p.UserId)
                .SelectMany(g =>
                {
                    var user = g.First().User;
                    var isPro = user?.IsPro == true
                        && (user.ProExpiresAt == null || user.ProExpiresAt > DateTime.UtcNow);
                    if (isPro) return g;

                    // Free: уведомления доступны только по одному профилю. Это также
                    // защищает кейс истёкшего Pro, у которого в БД осталось несколько
                    // включённых профилей.
                    var ordered = g
                        .OrderByDescending(p => p.NotificationsEnabledAt ?? p.CreatedAt)
                        .ThenBy(p => p.CreatedAt)
                        .ToList();

                    // Лишние включённые профили гасим в БД, а не только пропускаем:
                    // иначе UI показывает N активных тумблеров, а пуши идут по одному
                    // (downgrade Pro→Free или двойное включение наперегонки).
                    foreach (var extra in ordered.Skip(1))
                    {
                        extra.NotificationsEnabled = false;
                        disabledExtras++;
                    }

                    return ordered.Take(1);
                })
                .ToList();

            if (disabledExtras > 0)
            {
                // Сохраняем сразу, не дожидаясь SaveChanges алертов: состояние должно
                // выправиться, даже если тик дальше упадёт на парсинге/отправке.
                await _db.SaveChangesAsync();
                _logger.LogInformation(
                    "Disabled {Count} extra notification profiles for non-Pro users", disabledExtras);
            }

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
            var pushQueue = new List<(User User, Tender Tender)>();
            foreach (var profile in activeProfiles)
            {
                    var parsed = JsonSerializer.Deserialize<ParsedSearchParams>(
                        profile.ParsedParams!,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true});
                    if (parsed == null) continue;

                    // Отсечка флуда: только тендеры, опубликованные после включения
                    // уведомлений у профиля. Иначе первый тик после включения
                    // создал бы алерты на всю историю совпадений.
                    var matching = TenderService.ApplyFilters(allTenders.AsQueryable(), parsed)
                        .Where(t => t.PublishedAt > profile.NotificationsEnabledAt)
                        .ToList();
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

                    if (profile.User != null && !string.IsNullOrEmpty(profile.User.FcmToken))
                        pushQueue.Add((profile.User, tender));
                }
            }
            _db.Alerts.AddRange(newAlerts);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Created {Count} new alerts for {Profiles} profiles", newAlerts.Count, activeProfiles.Count);

            // Пуши шлём ПОСЛЕ сохранения алертов: если отправка упадёт, алерты
            // уже в БД → дедуп не даст продублировать их на следующем тике.
            await SendPushesAsync(pushQueue);
        }

        // Шлёт push на каждый новый алерт. Мёртвые токены (приложение удалено/
        // переустановлено — FCM отвечает Unregistered) обнуляем в User.FcmToken.
        private async Task SendPushesAsync(List<(User User, Tender Tender)> queue)
        {
            if (queue.Count == 0) return;

            var deadTokenUserIds = new HashSet<Guid>();
            int sent = 0;
            foreach (var (user, tender) in queue)
            {
                if (deadTokenUserIds.Contains(user.Id)) continue;
                if (string.IsNullOrEmpty(user.FcmToken)) continue;

                var result = await _pushSender.SendAsync(
                    user.FcmToken,
                    "Новый тендер по вашим фильтрам",
                    tender.Title ?? "Нажмите, чтобы открыть",
                    new Dictionary<string, string> { ["tenderId"] = tender.Id.ToString() });

                if (result == PushResult.Sent) sent++;
                else if (result == PushResult.InvalidToken) deadTokenUserIds.Add(user.Id);
            }

            if (deadTokenUserIds.Count > 0)
            {
                await _db.Users
                    .Where(u => deadTokenUserIds.Contains(u.Id))
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.FcmToken, (string?)null));
            }

            _logger.LogInformation(
                "Notifications: push sent={Sent}/{Total}, dead tokens cleared={Dead}",
                sent, queue.Count, deadTokenUserIds.Count);
        }
    }
}
