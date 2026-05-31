using System.Text.Json;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class ParserHealthMonitor : IParserHealthMonitor
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly object _lock = new();
        private readonly Dictionary<string, ParserHealthWindow> _windows = [];

        public void Report<T>(ParseResult<T> result)
        {
            if (string.IsNullOrWhiteSpace(result.ParserName))
                return;

            lock (_lock)
            {
                var now = DateTime.UtcNow;
                if (!_windows.TryGetValue(result.ParserName, out var window))
                {
                    window = new ParserHealthWindow(result.ParserName, now);
                    _windows[result.ParserName] = window;
                }

                window.WindowEnd = now;
                window.AttemptsTotal++;
                if (result.Success)
                {
                    window.SuccessTotal++;
                }
                else
                {
                    switch (result.FailureCategory)
                    {
                        case ParseFailureCategory.Transport:
                            window.FailedTransport++;
                            break;
                        case ParseFailureCategory.Semantic:
                            window.FailedSemantic++;
                            break;
                        default:
                            window.FailedStructural++;
                            break;
                    }
                }

                foreach (var field in result.FieldsExtracted)
                    window.Field(field).Extracted++;
                foreach (var field in result.FieldsMissing.Where(f => !result.FieldsExtracted.Contains(f)))
                    window.Field(field).Missing++;

                foreach (var issue in result.Issues)
                {
                    var key = $"{issue.Severity}|{issue.Field}|{issue.Message}";
                    if (!window.Issues.TryGetValue(key, out var stats))
                    {
                        stats = new ParserIssueHealthStats
                        {
                            Field = issue.Field,
                            Severity = issue.Severity,
                            Message = issue.Message,
                            SelectorXPath = issue.SelectorXPath
                        };
                        window.Issues[key] = stats;
                    }
                    stats.Count++;
                    stats.LastRawValue = issue.RawValue;
                }

                if (!string.IsNullOrWhiteSpace(result.RawHtmlSnapshotPath))
                    window.LastSnapshotPath = result.RawHtmlSnapshotPath;
            }
        }

        public IReadOnlyList<ParserHealthSnapshot> GetSnapshots()
        {
            lock (_lock)
            {
                return _windows.Values
                    .Select(w => w.ToSnapshot())
                    .OrderBy(s => s.ParserName)
                    .ToList();
            }
        }

        public IReadOnlyList<ParserHealthSample> DrainSamples(DateTime nowUtc)
        {
            lock (_lock)
            {
                var samples = new List<ParserHealthSample>();
                foreach (var window in _windows.Values.Where(w => w.AttemptsTotal > 0))
                {
                    var snapshot = window.ToSnapshot();
                    samples.Add(new ParserHealthSample
                    {
                        Id = Guid.NewGuid(),
                        ParserName = snapshot.ParserName,
                        WindowStart = snapshot.WindowStart,
                        WindowEnd = nowUtc,
                        AttemptsTotal = snapshot.AttemptsTotal,
                        SuccessTotal = snapshot.SuccessTotal,
                        FailedTransport = snapshot.FailedTransport,
                        FailedStructural = snapshot.FailedStructural,
                        FailedSemantic = snapshot.FailedSemantic,
                        FieldsExtractionStatsJson = JsonSerializer.Serialize(snapshot.Fields, JsonOptions),
                        IssuesJson = JsonSerializer.Serialize(snapshot.Issues, JsonOptions),
                        LastSnapshotPath = snapshot.LastSnapshotPath,
                        CreatedAt = nowUtc
                    });
                    window.Reset(nowUtc);
                }
                return samples;
            }
        }

        private sealed class ParserHealthWindow
        {
            public ParserHealthWindow(string parserName, DateTime now)
            {
                ParserName = parserName;
                WindowStart = now;
                WindowEnd = now;
            }

            public string ParserName { get; }
            public DateTime WindowStart { get; private set; }
            public DateTime WindowEnd { get; set; }
            public int AttemptsTotal { get; set; }
            public int SuccessTotal { get; set; }
            public int FailedTransport { get; set; }
            public int FailedStructural { get; set; }
            public int FailedSemantic { get; set; }
            public Dictionary<string, ParserFieldHealthStats> Fields { get; } = [];
            public Dictionary<string, ParserIssueHealthStats> Issues { get; } = [];
            public string? LastSnapshotPath { get; set; }

            public ParserFieldHealthStats Field(string name)
            {
                if (!Fields.TryGetValue(name, out var stats))
                {
                    stats = new ParserFieldHealthStats();
                    Fields[name] = stats;
                }
                return stats;
            }

            public ParserHealthSnapshot ToSnapshot()
            {
                return new ParserHealthSnapshot
                {
                    ParserName = ParserName,
                    WindowStart = WindowStart,
                    WindowEnd = WindowEnd,
                    AttemptsTotal = AttemptsTotal,
                    SuccessTotal = SuccessTotal,
                    FailedTransport = FailedTransport,
                    FailedStructural = FailedStructural,
                    FailedSemantic = FailedSemantic,
                    Fields = Fields.ToDictionary(
                        kv => kv.Key,
                        kv => new ParserFieldHealthStats
                        {
                            Extracted = kv.Value.Extracted,
                            Missing = kv.Value.Missing
                        }),
                    Issues = Issues.Values
                        .Select(i => new ParserIssueHealthStats
                        {
                            Field = i.Field,
                            Severity = i.Severity,
                            Message = i.Message,
                            Count = i.Count,
                            SelectorXPath = i.SelectorXPath,
                            LastRawValue = i.LastRawValue
                        })
                        .OrderByDescending(i => i.Count)
                        .ToList(),
                    LastSnapshotPath = LastSnapshotPath
                };
            }

            public void Reset(DateTime now)
            {
                WindowStart = now;
                WindowEnd = now;
                AttemptsTotal = 0;
                SuccessTotal = 0;
                FailedTransport = 0;
                FailedStructural = 0;
                FailedSemantic = 0;
                Fields.Clear();
                Issues.Clear();
                LastSnapshotPath = null;
            }
        }
    }
}
