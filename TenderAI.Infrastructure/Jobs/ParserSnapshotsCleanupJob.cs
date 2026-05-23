using Hangfire;
using TenderAI.Infrastructure.ExternalServices;

namespace TenderAI.Infrastructure.Jobs
{
    public class ParserSnapshotsCleanupJob
    {
        private readonly IParserHtmlSnapshotStore _store;

        public ParserSnapshotsCleanupJob(IParserHtmlSnapshotStore store)
        {
            _store = store;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 300)]
        public Task Run()
        {
            return _store.CleanupAsync();
        }
    }
}
