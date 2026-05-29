using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    // Backward-compatible facade for existing jobs/controllers.
    // New GPT capabilities should go into the focused services:
    // - TenderAnalysisGptService: tender scoring and deep analysis
    // - TenderChatGptService: profile chat and personal tender scoring
    // - CustomerAiSummaryGptService: customer analytics portrait
    public class GptService
    {
        private readonly TenderAnalysisGptService _tenderAnalysis;
        private readonly TenderChatGptService _chat;
        private readonly CustomerAiSummaryGptService _customerSummary;

        public GptService(
            TenderAnalysisGptService tenderAnalysis,
            TenderChatGptService chat,
            CustomerAiSummaryGptService customerSummary)
        {
            _tenderAnalysis = tenderAnalysis;
            _chat = chat;
            _customerSummary = customerSummary;
        }

        public Task<TenderScore?> ScoreTender(Tender tender)
            => _tenderAnalysis.ScoreTender(tender);

        public Task<DeepAnalysisDTO?> DeepAnalyze(
            Tender tender,
            string documentsText,
            CustomerProfileStats? customerStats = null)
            => _tenderAnalysis.DeepAnalyze(tender, documentsText, customerStats);

        public Task<CustomerAiSummaryResult?> GenerateCustomerAiSummary(
            CustomerProfile profile,
            CustomerProfileStats stats,
            IReadOnlyList<Contract> recentContracts)
            => _customerSummary.GenerateCustomerAiSummary(profile, stats, recentContracts);

        public Task<ChatActionResult?> ChatReply(
            SearchProfile profile,
            List<ChatMessageDTO> history,
            string userMessage)
            => _chat.ChatReply(profile, history, userMessage);

        public Task<List<PersonalScoreDTO>?> ScorePersonalBatch(
            SearchProfile profile,
            List<ChatMessageDTO> history,
            List<Tender> tenders)
            => _chat.ScorePersonalBatch(profile, history, tenders);
    }
}
