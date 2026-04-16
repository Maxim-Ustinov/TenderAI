using TenderAI.Core.Entities;
using TenderAI.Core.Services;
using TenderAI.Core.Interfaces;

namespace TenderAI.Infrastructure.Jobs
{
    public class DailyMonitoringJobs
    {
        private readonly TenderService _tenderService;
        private readonly IUserRepository _userRepository;
        private readonly IAlertRepository _alertRepository;
        private readonly IScoreRepository _scoreRepository;
        private readonly ITenderRepository _tenderRepository;
        private readonly GptService _gptService;
        public DailyMonitoringJobs(TenderService tenderService,IUserRepository userRepository, IAlertRepository alertRepository, IScoreRepository scoreRepository, ITenderRepository tenderRepository, GptService gptService)
        {
            _tenderService = tenderService;
            _userRepository = userRepository;
            _alertRepository = alertRepository;
            _scoreRepository = scoreRepository;
            _tenderRepository = tenderRepository;
            _gptService = gptService;
        }
        public async Task run()
        {
            var users = _userRepository.GetUsersWithNotifications();
            foreach (var user in users)
            {
                var tenders = _tenderService.GetTendersForUser(user.Id, null);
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
            await ScoreNewTenders();
        }
    
        private async Task ScoreNewTenders()
        {
            var allTenders = _tenderRepository.GetAll();
            foreach(var tender in allTenders)
            {
                if(_scoreRepository.GetByTenderId(tender.Id) == null)
                {
                    var score = await _gptService.ScoreTender(tender);
                    _scoreRepository.Add(score);
                }
            }
        }
    }
}