namespace TenderAI.Core.Entities
{
    public class Tender
    {
    public Guid Id { get; set; }
    public string ExternalId { get; set; }    
    public string? Title { get; set; }
    public string? TenderType { get; set; } 
    public string? RegionCode { get; set; } = null;
    public string? Url { get; set; }
    public string? SourcePlatform { get; set; }
    public string? LawType { get; set; }    
    public string? Stage { get; set; }    
    public TenderScore? TenderScore { get; set ;}
    public DateTime? PublishedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Время добавления тендера В НАШУ базу (DB-default now() на вставке, EF не
    // трогает на апдейте). PublishedAt с ЕИС — только дата (полночь UTC), поэтому
    // внутри одного дня лента сортируется вторично по CreatedAt DESC — чтобы
    // только что добавленные тендеры были наверху, а не тонули в произвольном порядке.
    public DateTime CreatedAt { get; set; }

    // Время, когда LotsParseJob обработал тендер (создал/догрузил лоты).
    // null — ещё не обрабатывался. Тендер с непустым LotsParsedAt джоб больше
    // не берёт — даже если лоты не извлеклись (непарсящийся шаблон страницы).
    // Это снимает бесконечный перепарсинг таких тендеров.
    public DateTime? LotsParsedAt { get; set; }

    // Время попытки детального обогащения HtmlParseJob (аналог LotsParsedAt).
    // null — ещё не обрабатывался. Незавершённые перепарсиваются не чаще раза
    // в сутки; снимает прежний костыль «брать только тендеры за 2 дня».
    public DateTime? DetailParsedAt { get; set; }

    // Участники из протокола подведения итогов (ветка A — по тендерам ленты).
    // ParticipantsCount — подано заявок, AdmittedCount — допущено (соответствует
    // требованиям). ParticipantsParsedAt — маркер обработки (как DetailParsedAt):
    // not null = пробовали, повторно не берём (несостоявшиеся/без протокола — норма).
    public int? ParticipantsCount { get; set; }
    public int? AdmittedCount { get; set; }
    public DateTime? ParticipantsParsedAt { get; set; }

    public Customer? Customer { get; set; }
    public TenderProcedure? TenderProcedure { get; set; }
    public ContractPrice? ContractPrice { get; set; }
    public ElectronicPlatform? ElectronicPlatform { get; set; }
    public string? PlanGraphPosition { get; set; }    // "202603193000457002000015" — номер позиции плана-графика
    public ContractExecution? ContractExecution { get; set; }
    public ParticipantRequirements? ParticipantRequirements { get; set; }
    public ContractConditions? ContractConditions { get; set; }
    public string? NationalRegime { get; set; }       // Применение нац. режима по ст. 14 — текст ПП РФ
    public BidAssurance? BidAssurance { get; set; }
    public ExecutionAssurance? ExecutionAssurance { get; set; }
    public QualityWarranty? QualityWarranty { get; set; }
    public string? BankingSupport { get; set; }       // "Банковское или казначейское сопровождение..."
    public List<TenderLot> Lots { get; set; } = [];
    public List<FinancialAssuranceItem> FinancialAssurance { get; set; } = [];
    public List<TenderDocument> Documents { get; set; } = [];
    }
}
