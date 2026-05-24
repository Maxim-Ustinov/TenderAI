using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring coordinator: выбирает активных заказчиков, у которых давно
    // не обновляли реестры контрактов/договоров, и ставит в очередь парсинг
    // 44-ФЗ + 223-ФЗ. Сам HTML не качает — это делает CustomerContractsParseJob.
    public class CustomerContractsRefreshJob
    {
        private readonly ICustomerProfileRepository _profiles;
        private readonly IConfiguration _config;
        private readonly ILogger<CustomerContractsRefreshJob> _logger;

        public CustomerContractsRefreshJob(
            ICustomerProfileRepository profiles,
            IConfiguration config,
            ILogger<CustomerContractsRefreshJob> logger)
        {
            _profiles = profiles;
            _config = config;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 3600)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run()
        {
            var refreshDays = Math.Max(1, _config.GetValue<int?>("Customer:ContractsRefreshDays") ?? 7);
            var activityDays = Math.Max(1, _config.GetValue<int?>("Customer:ContractsRefreshActivityDays") ?? 30);
            var batchSize = Math.Clamp(_config.GetValue<int?>("Customer:ContractsRefreshBatchSize") ?? 50, 1, 500);

            var inns = await _profiles.GetStaleActiveInnsAsync(refreshDays, activityDays, batchSize);
            if (inns.Count == 0)
            {
                _logger.LogInformation("CustomerContractsRefreshJob: no stale active customers");
                return;
            }

            var now = DateTime.UtcNow;
            foreach (var inn in inns)
            {
                BackgroundJob.Enqueue<CustomerContractsParseJob>(j => j.Run(inn, 44));
                BackgroundJob.Enqueue<CustomerContractsParseJob>(j => j.Run(inn, 223));

                var profile = await _profiles.GetByInnLightAsync(inn);
                if (profile != null)
                {
                    profile.ContractsSyncedAt = now;
                    await _profiles.UpdateAsync(profile);
                }
            }

            _logger.LogInformation(
                "CustomerContractsRefreshJob: enqueued {Count} customers (refreshDays={RefreshDays}, activityDays={ActivityDays})",
                inns.Count, refreshDays, activityDays);
        }
    }
}
