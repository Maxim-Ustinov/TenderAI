using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Jobs
{
    // Recurring coordinator: выбирает активных заказчиков, чья карточка организации
    // давно не обновлялась (ProfileSyncedAt устарел), и ставит в очередь UpsertCustomerJob.
    // Сам HTML не качает — это делает UpsertCustomerJob.
    //
    // Закрывает дыру: раньше UpsertCustomerJob триггерился ТОЛЬКО из Search/HtmlParse
    // по новым/недопарсенным тендерам, поэтому профиль синкался один раз в жизни и
    // больше никогда не обновлялся (и not_found из-за временного сбоя сайта застревал).
    public class CustomerProfileRefreshJob
    {
        private readonly ICustomerProfileRepository _profiles;
        private readonly IConfiguration _config;
        private readonly ILogger<CustomerProfileRefreshJob> _logger;

        public CustomerProfileRefreshJob(
            ICustomerProfileRepository profiles,
            IConfiguration config,
            ILogger<CustomerProfileRefreshJob> logger)
        {
            _profiles = profiles;
            _config = config;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 3600)]
        [AutomaticRetry(Attempts = 1, OnAttemptsExceeded = AttemptsExceededAction.Delete)]
        public async Task Run()
        {
            // refreshDays = 7 совпадает с гейтом в UpsertCustomerJob (skip, если
            // ProfileSyncedAt свежее 7 дней) — берём ровно те, что гейт пропустит.
            var refreshDays = Math.Max(1, _config.GetValue<int?>("Customer:OrganizationRefreshDays") ?? 7);
            var activityDays = Math.Max(1, _config.GetValue<int?>("Customer:ContractsRefreshActivityDays") ?? 30);
            var batchSize = Math.Clamp(_config.GetValue<int?>("Customer:OrganizationRefreshBatchSize") ?? 50, 1, 500);

            var inns = await _profiles.GetStaleProfileInnsAsync(refreshDays, activityDays, batchSize);
            if (inns.Count == 0)
            {
                _logger.LogInformation("CustomerProfileRefreshJob: no stale active profiles");
                return;
            }

            // Только enqueue — ProfileSyncedAt двигает сам UpsertCustomerJob (и в "ok",
            // и в "not_found" пути), поэтому повторно профиль попадёт сюда не раньше
            // чем через refreshDays. Дубли безопасны: у UpsertCustomerJob есть свой гейт.
            foreach (var inn in inns)
                BackgroundJob.Enqueue<UpsertCustomerJob>(j => j.Run(inn));

            _logger.LogInformation(
                "CustomerProfileRefreshJob: enqueued {Count} profiles (refreshDays={RefreshDays})",
                inns.Count, refreshDays);
        }
    }
}
