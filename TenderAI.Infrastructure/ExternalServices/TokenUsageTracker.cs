using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using TenderAI.Infrastructure.Database;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class TokenUsageTracker : ITokenUsageTracker
    {
        private readonly AppDbContext _db;
        private readonly ILogger<TokenUsageTracker> _log;
        private readonly decimal _costPerMillionIn;   // ₽ / 1M input tokens
        private readonly decimal _costPerMillionOut;  // ₽ / 1M output tokens
        private readonly decimal _dailyBudgetRub;

        public TokenUsageTracker(AppDbContext db, IConfiguration config, ILogger<TokenUsageTracker> log)
        {
            _db = db;
            _log = log;
            _costPerMillionIn = config.GetValue<decimal?>("OpenAI:CostPerMillionInputRub") ?? 40m;
            _costPerMillionOut = config.GetValue<decimal?>("OpenAI:CostPerMillionOutputRub") ?? 160m;
            _dailyBudgetRub = config.GetValue<decimal?>("DeepAnalysis:DailyBudgetRub") ?? 500m;
        }

        public async Task<BudgetStatus> CheckBudgetAsync(CancellationToken ct = default)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var row = await _db.DailyTokenUsages
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Date == today, ct);

            var current = row?.EstimatedCostRub ?? 0m;
            return new BudgetStatus(current >= _dailyBudgetRub, current, _dailyBudgetRub);
        }

        public async Task RecordUsageAsync(int tokensIn, int tokensOut, CancellationToken ct = default)
        {
            _log.LogInformation(
                "RecordUsageAsync: in={In}, out={Out}",
                tokensIn, tokensOut);

            // Полностью нулевая запись бесполезна (нет данных от GPT) — пропускаем
            if (tokensIn <= 0 && tokensOut <= 0)
            {
                _log.LogWarning("RecordUsageAsync: both tokensIn and tokensOut are 0, skipping");
                return;
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var addedCost = ComputeCost(tokensIn, tokensOut);
            var now = DateTime.UtcNow;

            // Атомарный UPSERT через PostgreSQL ON CONFLICT — безопасно при параллельных Hangfire воркерах.
            // EF Core параметризует ввод. "Date" — PK, остальные колонки инкрементируются.
            var sql = """
                INSERT INTO "DailyTokenUsages" ("Date", "TokensIn", "TokensOut", "EstimatedCostRub", "DeepAnalysisCount", "UpdatedAt")
                VALUES ({0}, {1}, {2}, {3}, 1, {4})
                ON CONFLICT ("Date") DO UPDATE SET
                  "TokensIn" = "DailyTokenUsages"."TokensIn" + EXCLUDED."TokensIn",
                  "TokensOut" = "DailyTokenUsages"."TokensOut" + EXCLUDED."TokensOut",
                  "EstimatedCostRub" = "DailyTokenUsages"."EstimatedCostRub" + EXCLUDED."EstimatedCostRub",
                  "DeepAnalysisCount" = "DailyTokenUsages"."DeepAnalysisCount" + 1,
                  "UpdatedAt" = EXCLUDED."UpdatedAt"
                """;

            var affected = await _db.Database.ExecuteSqlRawAsync(
                sql,
                new object[] { today, (long)tokensIn, (long)tokensOut, addedCost, now },
                ct);

            _log.LogInformation(
                "RecordUsageAsync: upsert OK (rows affected={Rows}, addedCost={Cost:F4} ₽, date={Date})",
                affected, addedCost, today);
        }

        private decimal ComputeCost(int tokensIn, int tokensOut)
        {
            return Math.Round(
                tokensIn * _costPerMillionIn / 1_000_000m
                + tokensOut * _costPerMillionOut / 1_000_000m,
                4);
        }
    }
}
