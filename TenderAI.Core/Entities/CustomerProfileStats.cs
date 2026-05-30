namespace TenderAI.Core.Entities
{
    // Кеш агрегатов + AI-описание для одного CustomerProfile (1:1).
    // Все числовые поля — производные от Contract[], пересчитываются
    // CustomerStatsCalculator после каждого пакета новых контрактов.
    // AiSummary генерируется GPT реже, по триггеру дельты (см. блок 7 плана).
    public class CustomerProfileStats
    {
        // PK совпадает с FK на CustomerProfile.Id (1:1 shared PK).
        public Guid CustomerProfileId { get; set; }
        public CustomerProfile? CustomerProfile { get; set; }

        public int TotalContracts { get; set; }
        public decimal TotalContractsValue { get; set; }
        public int ContractsLast12Months { get; set; }

        // Средний % снижения цены по тем контрактам, где InitialPrice > 0
        // и FinalPrice != null. Null если таких контрактов нет.
        public decimal? AvgSavingsPercent { get; set; }

        // Среднее число участников на контракт. Заполняется когда добавим
        // парсинг протоколов рассмотрения заявок (не на первом этапе).
        public decimal? AvgParticipantsPerContract { get; set; }

        public int UniqueSuppliersCount { get; set; }

        // Доля контрактов где FinalPrice == InitialPrice. Сигнал на низкую
        // конкуренцию ("часто заходит один игрок").
        public decimal ContractsWithoutSavingsPercent { get; set; }

        public int SmpContractsCount { get; set; }
        public decimal SmpContractsPercent { get; set; }

        public int TerminatedContractsCount { get; set; }
        public decimal TerminatedContractsPercent { get; set; }

        public decimal? AvgContractValue { get; set; }

        // JSON: [{inn, name, count, totalValue}, ...] — топ-5 поставщиков.
        // Используется в AI-промпте для качественного описания.
        public string? TopSuppliersJson { get; set; }

        // JSON: [{code, name, count, totalValue}, ...] — топ-5 категорий ОКПД2.
        public string? TopOkpdJson { get; set; }

        // Текст от GPT, 3-5 предложений на русском. null до первой генерации.
        public string? AiSummary { get; set; }

        // 0-100, готовый компонент customerReliability для формулы OverallScore
        // в DeepAnalysis. Возвращается GPT вместе с AiSummary.
        public int? ReliabilityScore { get; set; }

        // JSON: ["Высокая доля расторгнутых контрактов (15%)", ...] — список
        // красных флагов для использования в Risks DeepAnalysis.
        public string? RedFlagsJson { get; set; }

        public DateTime? AiSummaryGeneratedAt { get; set; }

        // На скольких контрактах основан текущий AiSummary. Используется
        // в формуле триггера пересчёта: delta = TotalContracts - AiSummaryBasedOnContractCount.
        public int AiSummaryBasedOnContractCount { get; set; }

        public int AiSummaryTokensUsed { get; set; }

        // Когда числовые поля пересчитывались последний раз.
        public DateTime CalculatedAt { get; set; }

        // Versioned Customer Analytics v2 snapshot. Код работает с typed DTO
        // CustomerAnalyticsSnapshot, БД хранит JSON для гибкого расширения блоков.
        public string? AdvancedAnalyticsJson { get; set; }
        public int AdvancedAnalyticsVersion { get; set; }
        public DateTime? AdvancedAnalyticsCalculatedAt { get; set; }

        // Когда статистика стала полной для текущего набора контрактов:
        // реестры контрактов успешно синхронизированы и у всех найденных
        // Contract проставлен DetailsParsedAt. Пока null — AI не должен
        // использовать эти агрегаты как финальный baseline.
        public DateTime? StatsCompletedAt { get; set; }
    }
}
