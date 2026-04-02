using TenderAI.Core.Entities;
using TenderAI.Core.Services;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Jobs
{
    public class DailyMonitoringJobs
    {
        private readonly TenderService _tenderService;
        private readonly IUserRepository _userRepository;
        private readonly ISearchRepository _searchRepository;
        private readonly ITenderRepository _tenderRepository;
        private readonly IAlertRepository _alertRepository;
        public DailyMonitoringJobs(TenderService tenderService,IUserRepository userRepository, ISearchRepository searchRepository, ITenderRepository tenderRepository, IAlertRepository alertRepository)
        {
            _tenderService = tenderService;
            _userRepository = userRepository;
            _searchRepository = searchRepository;
            _tenderRepository = tenderRepository;
            _alertRepository = alertRepository;
        }
        public async Task run()
        {
            var users = _userRepository.GetUsersWithNotifications();
            foreach (var user in users)
            {
                var tenders = _tenderService.GetTendersForUser(user.Id);
                foreach (var tender in tenders)
                {
                    if(!_alertRepository.Exists(user.Id, tender.Id))
                    {
                        _alertRepository.Add(new Alert
                        {
                            Id = Guid.NewGuid(),
                            UserId = user.Id,
                            TenderId = tender.Id,
                            SentAt = DateTime.UtcNow
                        });
                    }
                }
            }
        }
    }
}