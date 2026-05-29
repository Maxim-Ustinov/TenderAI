namespace TenderAI.Core.Entities
{
    // Профиль заказчика в нашей системе — единая запись на ИНН.
    // НЕ путать с owned-сущностью Customer внутри Tender: та хранит снимок
    // данных заказчика с конкретного тендера, этот — справочник, который
    // парсится с zakupki.gov.ru/epz/organization/view{LawType}/info.html и
    // потом используется для аналитики и AI-описания.
    public class CustomerProfile
    {
        public Guid Id { get; set; }

        // ИНН — естественный ключ. Заказчик может быть зарегистрирован и по 44,
        // и по 223 (разные agencyId/ИКУ), но ИНН один — объединяем в один профиль.
        public string Inn { get; set; } = null!;

        public string? Kpp { get; set; }
        public string? Ogrn { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public string? Address { get; set; }

        // Дата постановки на учёт в ЕИС. Свежие конторы (<1 года) = повышенный риск.
        public DateTime? RegisteredAt { get; set; }

        // Список ОКВЭДов как JSON-массив строк. JSON, потому что массив строк
        // в EF Core с Postgres проще хранить в jsonb, чем городить отдельную таблицу.
        public string? OkvedsJson { get; set; }

        public string? OkpoCode { get; set; }
        public string? OkatoCode { get; set; }
        public string? OktmoCode { get; set; }

        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }

        // Идентификационный код заказчика. У одного ИНН может быть несколько ИКУ
        // (44 + 223 раздельно) — храним массив через JSON.
        public string? IcoCodesJson { get; set; }

        // Когда последний раз дёргали /epz/organization/view. Используется
        // в UpsertCustomerJob для skip'а свежих справочных данных.
        public DateTime ProfileSyncedAt { get; set; }

        // Когда последний раз дёргали реестры контрактов/договоров заказчика.
        // Это отдельный timestamp: свежая карточка организации не означает,
        // что история контрактов уже загружена.
        public DateTime? ContractsSyncedAt { get; set; }

        // Отдельные отметки по реестрам. ContractsSyncedAt считается готовым
        // только когда оба закона успешно прошли хотя бы раз.
        public DateTime? Contracts44SyncedAt { get; set; }
        public DateTime? Contracts223SyncedAt { get; set; }

        // Статус последней попытки парсинга реестра по конкретному закону:
        // null — ещё не пробовали, "ok" — успешно (SyncedAt должен быть выставлен),
        // "parse_error" — структурная/семантическая ошибка парсера. Нужно, чтобы
        // permanent semantic-fail одного из реестров не блокировал StatsCompletedAt
        // и AI-summary навсегда: CustomerStatsRecalcJob трактует "parse_error" как
        // "по этому закону данных не будет" и считает закон baseline-готовым.
        public string? Contracts44SyncStatus { get; set; }
        public string? Contracts223SyncStatus { get; set; }

        // not_found | blocked | ok — для graceful degradation при бане/опечатке.
        public string? SyncStatus { get; set; }

        public DateTime CreatedAt { get; set; }

        public CustomerProfileStats? Stats { get; set; }
        public List<Contract> Contracts { get; set; } = [];
    }
}
