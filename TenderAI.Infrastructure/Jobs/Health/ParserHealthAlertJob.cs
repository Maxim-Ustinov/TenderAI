using System.Text;
using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.Jobs
{
    public class ParserHealthAlertJob
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly AppDbContext _db;
        private readonly IEmailSender _emailSender;
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;
        private readonly ILogger<ParserHealthAlertJob> _logger;

        public ParserHealthAlertJob(
            AppDbContext db,
            IEmailSender emailSender,
            IConfiguration config,
            IMemoryCache cache,
            ILogger<ParserHealthAlertJob> logger)
        {
            _db = db;
            _emailSender = emailSender;
            _config = config;
            _cache = cache;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 120)]
        public async Task Run()
        {
            if (!(_config.GetValue<bool?>("ParserHealth:AlertsEnabled") ?? true))
                return;

            var alertEmail = _config["ParserHealth:AlertEmail"];
            if (string.IsNullOrWhiteSpace(alertEmail))
            {
                _logger.LogWarning(
                    "ParserHealth: AlertEmail is not configured (ParserHealth:AlertEmail). Alerts disabled.");
                return;
            }

            var now = DateTime.UtcNow;
            var recentMinutes = Math.Max(5, _config.GetValue<int?>("ParserHealth:RecentWindowMinutes") ?? 60);
            var baselineDays = Math.Max(1, _config.GetValue<int?>("ParserHealth:BaselineDays") ?? 7);
            var recentSince = now.AddMinutes(-recentMinutes);
            var baselineSince = now.AddDays(-baselineDays);

            var recentSamples = await _db.ParserHealthSamples
                .AsNoTracking()
                .Where(s => s.WindowEnd >= recentSince)
                .ToListAsync();
            if (recentSamples.Count == 0)
                return;

            var baselineSamples = await _db.ParserHealthSamples
                .AsNoTracking()
                .Where(s => s.WindowEnd >= baselineSince && s.WindowEnd < recentSince)
                .ToListAsync();

            var minAttempts = Math.Max(1, _config.GetValue<int?>("ParserHealth:MinRecentAttemptsForAlert") ?? 5);
            var transportThreshold = _config.GetValue<double?>("ParserHealth:TransportFailurePctThreshold") ?? 30;
            var structuralThreshold = _config.GetValue<double?>("ParserHealth:StructuralFailurePctThreshold") ?? 50;
            var semanticThreshold = _config.GetValue<double?>("ParserHealth:SemanticFailurePctThreshold") ?? 50;
            var fieldDropThreshold = _config.GetValue<double?>("ParserHealth:FieldCoverageDropPctThreshold") ?? 30;
            var minBaselineFieldSamples = Math.Max(1, _config.GetValue<int?>("ParserHealth:MinBaselineFieldSamples") ?? 20);
            var minRecentFieldSamples = Math.Max(1, _config.GetValue<int?>("ParserHealth:MinRecentFieldSamples") ?? 5);
            var cooldownMinutes = Math.Max(1, _config.GetValue<int?>("ParserHealth:AlertCooldownMinutes") ?? 60);

            foreach (var recentGroup in recentSamples.GroupBy(s => s.ParserName))
            {
                var recent = Aggregate(recentGroup);
                if (recent.AttemptsTotal < minAttempts)
                    continue;

                var baseline = Aggregate(baselineSamples.Where(s => s.ParserName == recent.ParserName));
                var reasons = new List<string>();

                var transportPct = Percent(recent.FailedTransport, recent.AttemptsTotal);
                if (transportPct >= transportThreshold)
                    reasons.Add($"Transport failures: {transportPct:0.0}% ({recent.FailedTransport}/{recent.AttemptsTotal})");

                var structuralPct = Percent(recent.FailedStructural, recent.AttemptsTotal);
                if (structuralPct >= structuralThreshold)
                    reasons.Add($"Structural failures: {structuralPct:0.0}% ({recent.FailedStructural}/{recent.AttemptsTotal})");

                var semanticPct = Percent(recent.FailedSemantic, recent.AttemptsTotal);
                if (semanticPct >= semanticThreshold)
                    reasons.Add($"Semantic failures: {semanticPct:0.0}% ({recent.FailedSemantic}/{recent.AttemptsTotal})");

                foreach (var field in recent.Fields)
                {
                    if (!baseline.Fields.TryGetValue(field.Key, out var baseField))
                        continue;
                    if (field.Value.Total < minRecentFieldSamples || baseField.Total < minBaselineFieldSamples)
                        continue;

                    var drop = baseField.ExtractionPercent - field.Value.ExtractionPercent;
                    if (drop >= fieldDropThreshold)
                    {
                        reasons.Add(
                            $"Field '{field.Key}' coverage dropped: {baseField.ExtractionPercent:0.0}% → {field.Value.ExtractionPercent:0.0}%");
                    }
                }

                if (reasons.Count == 0)
                    continue;

                // Cooldown ключуем только по ParserName: новая комбинация
                // reasons не должна сбрасывать тишину, иначе при медленной
                // деградации спамим почту каждые 5 минут.
                var cacheKey = $"parser-health-alert:{recent.ParserName}";
                if (_cache.TryGetValue(cacheKey, out _))
                    continue;

                await SendAlert(alertEmail, recent, baseline, reasons, recentMinutes);
                _cache.Set(cacheKey, true, TimeSpan.FromMinutes(cooldownMinutes));
            }
        }

        private async Task SendAlert(
            string email,
            AggregatedHealth recent,
            AggregatedHealth baseline,
            List<string> reasons,
            int recentMinutes)
        {
            var subject = $"[TenderScope] Parser warning: {recent.ParserName}";
            var body = new StringBuilder();
            body.AppendLine($"Parser: {recent.ParserName}");
            body.AppendLine($"Window: last {recentMinutes} minutes");
            body.AppendLine($"Attempts: {recent.AttemptsTotal}, success: {recent.SuccessTotal}");
            body.AppendLine();
            body.AppendLine("Reasons:");
            foreach (var reason in reasons)
                body.AppendLine($"- {reason}");

            if (recent.Issues.Count > 0)
            {
                body.AppendLine();
                body.AppendLine("Top issues:");
                foreach (var issue in recent.Issues.Take(3))
                {
                    body.AppendLine($"- [{issue.Severity}] {issue.Field ?? "general"}: {issue.Message} x{issue.Count}");
                    if (!string.IsNullOrWhiteSpace(issue.SelectorXPath))
                        body.AppendLine($"  selector: {issue.SelectorXPath}");
                }
            }

            if (!string.IsNullOrWhiteSpace(recent.LastSnapshotPath))
            {
                body.AppendLine();
                body.AppendLine($"Last HTML snapshot: {recent.LastSnapshotPath}");
            }

            if (baseline.AttemptsTotal > 0)
            {
                body.AppendLine();
                body.AppendLine($"Baseline attempts: {baseline.AttemptsTotal}, success: {baseline.SuccessTotal}");
            }

            try
            {
                await _emailSender.SendAsync(email, subject, body.ToString());
                _logger.LogWarning("ParserHealth: alert sent for {ParserName}", recent.ParserName);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "ParserHealth: failed to send alert for {ParserName}", recent.ParserName);
            }
        }

        private static AggregatedHealth Aggregate(IEnumerable<ParserHealthSample> samples)
        {
            var result = new AggregatedHealth();
            foreach (var sample in samples)
            {
                result.ParserName = sample.ParserName;
                result.AttemptsTotal += sample.AttemptsTotal;
                result.SuccessTotal += sample.SuccessTotal;
                result.FailedTransport += sample.FailedTransport;
                result.FailedStructural += sample.FailedStructural;
                result.FailedSemantic += sample.FailedSemantic;
                if (!string.IsNullOrWhiteSpace(sample.LastSnapshotPath))
                    result.LastSnapshotPath = sample.LastSnapshotPath;

                foreach (var field in DeserializeFields(sample.FieldsExtractionStatsJson))
                {
                    if (!result.Fields.TryGetValue(field.Key, out var stats))
                    {
                        stats = new ParserFieldHealthStats();
                        result.Fields[field.Key] = stats;
                    }
                    stats.Extracted += field.Value.Extracted;
                    stats.Missing += field.Value.Missing;
                }

                foreach (var issue in DeserializeIssues(sample.IssuesJson))
                {
                    var key = $"{issue.Severity}|{issue.Field}|{issue.Message}";
                    if (!result.IssueMap.TryGetValue(key, out var stats))
                    {
                        stats = new ParserIssueHealthStats
                        {
                            Field = issue.Field,
                            Severity = issue.Severity,
                            Message = issue.Message,
                            SelectorXPath = issue.SelectorXPath
                        };
                        result.IssueMap[key] = stats;
                    }
                    stats.Count += issue.Count;
                    stats.LastRawValue = issue.LastRawValue;
                }
            }

            result.Issues = result.IssueMap.Values.OrderByDescending(i => i.Count).ToList();
            return result;
        }

        private static Dictionary<string, ParserFieldHealthStats> DeserializeFields(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return [];
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, ParserFieldHealthStats>>(json, JsonOptions) ?? [];
            }
            catch
            {
                return [];
            }
        }

        private static List<ParserIssueHealthStats> DeserializeIssues(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return [];
            try
            {
                return JsonSerializer.Deserialize<List<ParserIssueHealthStats>>(json, JsonOptions) ?? [];
            }
            catch
            {
                return [];
            }
        }

        private static double Percent(int value, int total)
        {
            return total <= 0 ? 0 : value * 100.0 / total;
        }

        private sealed class AggregatedHealth
        {
            public string ParserName { get; set; } = "";
            public int AttemptsTotal { get; set; }
            public int SuccessTotal { get; set; }
            public int FailedTransport { get; set; }
            public int FailedStructural { get; set; }
            public int FailedSemantic { get; set; }
            public Dictionary<string, ParserFieldHealthStats> Fields { get; } = [];
            public Dictionary<string, ParserIssueHealthStats> IssueMap { get; } = [];
            public List<ParserIssueHealthStats> Issues { get; set; } = [];
            public string? LastSnapshotPath { get; set; }
        }
    }
}
