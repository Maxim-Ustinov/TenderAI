using Hangfire;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Jobs
{
    public class EmailCodeCleanupJob
    {
        private readonly IEmailVerificationCodeRepository _repo;

        public EmailCodeCleanupJob(IEmailVerificationCodeRepository repo)
        {
            _repo = repo;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 60)]
        public async Task Run()
        {
            await _repo.DeleteExpired();
        }
    }
}


