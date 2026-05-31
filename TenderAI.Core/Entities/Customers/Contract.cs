namespace TenderAI.Core.Entities
{
    // Лёгкая запись контракта (44-ФЗ) / договора (223-ФЗ) — общая сущность,
    // различаем через поле LawType. Намеренно без ТЗ, документов, объектов
    // закупки и длинных описаний: эти поля нужны на странице тендера,
    // а здесь хранится только то, что идёт в агрегаты CustomerProfileStats
    // и в AI-описание (топ-поставщики, топ-ОКПД, % снижения).
    //
    // Парсится из реестров:
    //   44-ФЗ: zakupki.gov.ru/epz/contract/search/results.html?searchString={INN}&fz44=on
    //   223-ФЗ: zakupki.gov.ru/epz/contractfz223/search/results.html?searchString={INN}
    public class Contract
    {
        public Guid Id { get; set; }

        // Реестровый номер контракта на zakupki — уникальный, дедупим по нему.
        public string RegistryNumber { get; set; } = null!;

        // 44 или 223. Int для компактности и индексации.
        public int LawType { get; set; }

        // Внутренний ID карточки на zakupki — нужен для построения URL детальных
        // страниц 223-ФЗ (`/epz/contractfz223/card/contract-info.html?id=N`).
        // У 44-ФЗ для деталей достаточно RegistryNumber → поле остаётся null.
        public string? SourceInternalId { get; set; }

        // ИНН заказчика — FK на CustomerProfile.Inn (мягкая связь по строке,
        // не Guid, потому что CustomerProfile может ещё не существовать на
        // момент парсинга контракта; в этом случае создаём профиль upsert'ом).
        public string CustomerInn { get; set; } = null!;
        public CustomerProfile? CustomerProfile { get; set; }

        public string? SupplierInn { get; set; }
        public string? SupplierName { get; set; }

        // Реестровый номер тендера-родителя (от него этот контракт заключён).
        // Заполняется на этапе Блок 3.2 (Contract44DetailParser извлекает из
        // ссылки `Номер извещения об осуществлении закупки`). У 223-ФЗ часто
        // null — закон позволяет закупку без извещения.
        public string? TenderRegNumber { get; set; }

        public decimal? InitialPrice { get; set; }   // НМЦК
        public decimal? FinalPrice { get; set; }      // цена контракта после торгов
                                                       // (обновляется при допсоглашениях)

        // Computed: (InitialPrice - FinalPrice) / InitialPrice * 100. Храним
        // материализованно, чтобы не считать в каждом агрегате. Null если
        // InitialPrice null/0 или FinalPrice null.
        public decimal? SavingsPercent { get; set; }

        public string? OkpdCode { get; set; }
        public string? OkpdName { get; set; }

        // Способ закупки / определения поставщика: электронный аукцион, конкурс,
        // закупка у единственного поставщика, иной способ по 223-ФЗ и т.п.
        // Парсится с детальной страницы контракта/договора и используется в
        // Customer Analytics v2 для оценки конкурентности заказчика.
        public string? ProcurementMethod { get; set; }

        // "Исполнение" / "Исполнение прекращено" / "Исполнение завершено" / "Заключение"
        public string? Stage { get; set; }

        public DateTime? ConcludedAt { get; set; }
        public DateTime? ExecutionStartAt { get; set; }
        public DateTime? ExecutionEndAt { get; set; }

        // Удобный флаг для агрегатов: Stage == "Исполнение прекращено".
        public bool IsTerminated { get; set; }

        // Закупка для СМП/СОНКО.
        public bool IsSmp { get; set; }

        public string? Url { get; set; }

        // Когда последний раз перепроверяли на zakupki. CustomerContractsRefreshJob
        // обновляет активные контракты с LastSyncedAt < now - N days
        // (статусы и цены меняются: расторжение, допсоглашения).
        public DateTime LastSyncedAt { get; set; }

        // Когда последний раз пробовали обогатить детали (SupplierInn, OkpdCode,
        // InitialPrice). null = ещё не пробовали → ContractDetailParseJob возьмёт
        // в работу. not null = пробовали, не возвращаемся (даже если ничего не
        // нашли — у 223-ФЗ часто нет SupplierInn, это нормально).
        public DateTime? DetailsParsedAt { get; set; }

        // Участники из протокола подведения итогов (ветка B — бэкфилл по контрактам
        // через TenderRegNumber). ParticipantsCount — подано заявок, AdmittedCount —
        // допущено. ParticipantsParsedAt — маркер (как DetailsParsedAt): not null =
        // пробовали, повторно не берём (несостоявшиеся/без протокола — норма).
        public int? ParticipantsCount { get; set; }
        public int? AdmittedCount { get; set; }
        public DateTime? ParticipantsParsedAt { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
