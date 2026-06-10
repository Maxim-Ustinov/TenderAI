**Язык общения:** отвечать пользователю на русском, технические имена/код оставлять как есть.

# TenderAI

Мобильное приложение (Flutter) для участников госзакупок РФ. Юзер описывает что ищет → GPT парсит в фильтры → бэк мониторит `zakupki.gov.ru` → push-уведомления + AI-оценка.

**Аудитория:** ИП/малые ООО без тендерного отдела. Не для крупняка (у них Контур).
**MVP scope:** 44-ФЗ + 223-ФЗ через `zakupki.gov.ru`. Коммерческие площадки — после релиза.
**Pro:** 699 руб/мес.
**Статус на 20.05.2026:** MVP-пайплайн уже собран end-to-end (поиск → профиль/чат → лента → сохранённые → deep analysis). Основной фокус до релиза: безопасность/деплой, Pro/paywall, платежи, push и полировка UX.

---

## Как это работает (обзор системы)

Ядро — **конвейер обогащения тендера**: запись прилетает из ленты zakupki → обрастает деталями → получает быструю и глубокую AI-оценку → порождает профиль заказчика с историей контрактов → попадает к юзеру через профиль поиска и чат с GPT. Вокруг — сквозные подсистемы (авторизация, уведомления, закладки, оплата, наблюдаемость парсеров).

```text
zakupki.gov.ru
   │ SearchPagesJob (*/5)                                              ┐
   ▼                                                                   │ Feed
[Tender] ──HtmlParseJob · LotsParseJob · DocumentLinksJob──► детали, лоты, документы ┘
   │
   ├─► ScoringJob (*/10) ───────────────► TenderScore (быстрый)              ← Scoring
   │
   ├─► DeepAnalysisEnqueueJob (*/30) ─► DeepAnalysisJob:                      ← DeepAnalysis
   │        документы → S3 → текст → GPT → Aggregator → TenderScore (deep)
   │
   ├─► UpsertCustomerJob ─► CustomerProfile ─► CustomerContractsParseJob       ← Customers
   │        контракты 44/223 → ContractDetailParseJob → StatsRecalc → snapshot → GPT-портрет
   │
   └─► NotificationJob (*/5) ─► Alert ─► push                                 ← Alerts

Юзер: чат → TenderChatGptService {action} → SearchProfile → лента (ApplyFilters) + персональный скор   ← Search
```

Приложение делится на **функциональные модули** (они же — директории Фазы 1 реорга). Пять образуют конвейер данных, семь — сквозные.

### Конвейеры данных

**Feed** — *лента тендеров, ядро ингеста.* `SearchPagesJob` (раз в 5 мин) дёргает HTML-поиск zakupki по 44-ФЗ и 223-ФЗ (все стадии), `GoszakupkiSearchCardParser` достаёт базовые поля с карточек → создаёт `Tender`. `HtmlParseJob` заходит в детальную страницу и догоняет детали (`GoszakupkiParser`: контакты, обеспечения, нацрежим, даты). `LotsParseJob`, `DocumentLinksParseJob`, `UpdateCheckJob` добивают лоты, документы и переобновления. Tender и все его owned-сущности (Customer, ContractPrice, обеспечения, лоты) рождаются здесь.

**Scoring** — *быстрый AI-скоринг.* `ScoringJob` (раз в 10 мин) гоняет каждый новый тендер через `TenderAnalysisGptService.ScoreTender` → пишет быстрые поля `TenderScore` (Profitability/Competition/Description, числа 0–100). Дёшево (~0.03 коп/тендер), используется как SQL-фильтр.

**DeepAnalysis** — *глубокий анализ документов.* `DeepAnalysisEnqueueJob` (раз в 30 мин) отбирает перспективные тендеры → `DeepAnalysisJob`: скачивает документы (`DocumentDownloader`) → S3 → извлекает текст (`DocumentTextExtractor`) → GPT `DeepAnalyze` → `DeepAnalysisAggregator` детерминированно (формулой в C#, не GPT) считает OverallScore/recommendation → deep-поля `TenderScore`. Защита от трат: ранний budget guard + кеш по `AttachmentsFingerprint`. `TokenUsageTracker` учитывает расходы в `DailyTokenUsage`.

**Search** — *профиль поиска + чат + лента для юзера.* `GptController POST /chat` оркестрирует: `TenderChatGptService.ChatReply` (GPT возвращает JSON `{reply, action, newFilters}`) → при `updateFilters` перезаписывает `SearchProfile.ParsedParams` (полная замена) → `TenderService.GetTendersForUser` (top-20, `ApplyFilters` в SQL) → для Pro `ScorePersonalBatch` → `PersonalTenderScore`. Это «лицо» приложения для пользователя.

**Customers** — *аналитика заказчиков.* Из `Feed` извлекается ИНН → `UpsertCustomerJob` (`CustomerOrganizationParser`) создаёт `CustomerProfile`. Дальше по ИНН **исчерпывающе** тянется история: `CustomerContractsParseJob`(44/223) → `Contracts*ListParser`, детали `ContractDetailParseJob` → `Contract*DetailParser`. `CustomerStatsRecalcJob` → `CustomerStatsCalculator` + `CustomerAdvancedStatsCalculator` (+`ProcurementMethodClassifier`) → агрегаты и versioned snapshot. `CustomerAiSummaryJob` → GPT-портрет заказчика. `CustomerContractsRefreshJob` (ежедневно) обновляет. **Важно:** контракты бэкфиллятся по ИНН, а тендеры (извещения) — нет; в БД лежит только то, что прошло через ленту `Feed`.

### Сквозные модули

**Auth** — регистрация (email-код через SMTP + Cloudflare Turnstile) → JWT 7 дней + дефолт-профиль; вход; принудительный logout. `EmailCodeCleanupJob` чистит просроченные коды.

**Alerts** — `NotificationJob` (раз в 5 мин) матчит активные профили с новыми тендерами → `Alert`; `PushSender` (Firebase, в планах) шлёт push.

**Saved** — закладки тендеров (`SavedController` / `SavedService` / `SavedTender`).

**Billing** — Pro/фримиум: `Payment`, проверки `IsPro`, лимиты (чат, реанализ). ЮKassa — в планах.

**Health** — наблюдаемость парсеров: каждый парсер возвращает `ParseResult`, `ParserHealthMonitor` собирает метрики → `ParserHealthFlushJob`/`AlertJob`/`SnapshotsCleanupJob` → `ParserHealthSample` + email-алерты при деградации. Сюда же debug-контроллеры и сырые HTML-снапшоты.

**Gpt** *(shared)* — общая GPT-инфраструктура: `GptRuntime` (`SemaphoreSlim(20)`, JSON options), `GptJson`, singleton `OpenAIClient`, фасад `GptService`. Провайдер и модели задаются через `OpenAI:*` config; по умолчанию прямой OpenAI Platform (`BaseUrl=https://api.openai.com/v1`) и `gpt-4o-mini`. Модуль-специфичные GPT-сервисы живут в своих модулях.

**Platform** *(shared)* — `AppDbContext`, миграции, репозитории, `RegionMap`, общие DTO (`PagedResult`).

---

## Ключевые архитектурные решения

**Гибридный двухступенчатый парсинг.** `SearchPagesJob` парсит HTML-страницу поиска `extendedsearch/results.html` через HtmlAgilityPack и извлекает базовые поля (Title, Stage, TenderType, Customer.Organization, ContractPrice.StartPrice, Currency, PublishedAt, UpdatedAt) прямо с карточек результатов — этого достаточно для отображения тендера в ленте и AI-скоринга. `GoszakupkiParser` (бывш. `HtmlParser`) запускается фоновым `HtmlParseJob` и **догоняет детальные поля** (Email, Phone, PostalAddress, Location, ResponsiblePerson, TenderProcedure-даты, Region/RegionCode) когда zakupki публикует детальную HTML-страницу. Парсеры ЕИС живут в `ExternalServices/Sources/Goszakupki/` — папка готова под расширение на другие источники (B2B-Center, Roseltorg и т.п.). Ключевые особенности:
- **Почему не RSS:** zakupki RSS отдаёт максимум 10 записей независимо от `recordsPerPage`, плюс игнорирует комбинацию `fz44+fz223` (отдаёт только 223). HTML-поиск нормально работает с `recordsPerPage=_100` и фильтрами стадий.
- Парсер дёргает search-страницу дважды за тик: `?fz44=on&af=on&ca=on&pc=on&pa=on&recordsPerPage=_10&sortBy=UPDATE_DATE` и аналогично для `fz223` в dev-режиме; перед продом поднять до `_100`. Все 4 стадии (Подача заявок / Работа комиссии / Завершена / Отменена) включены.
- Селекторы: `//div[contains(@class, 'search-registry-entry-block')]` → карточка, внутри `registry-entry__header-top__title` (закон+тип), `registry-entry__header-mid__number/a` (regNumber+URL), `registry-entry__header-mid__title` (стадия), `registry-entry__body-block` пары title/value (Объект закупки, Заказчик), `price-block__value`, `data-block__title`+`data-block__value` (даты).
- При совпадении `ExternalId` — обновляем `UpdatedAt`/`Stage` если на странице поиска свежее (это сигнал для `UpdateCheckJob` про переанализ).
- HTML-страница свежего тендера может быть **недоступна часами** после появления в поиске — это нормально. `HtmlParseJob` ретраит каждые 5 минут.
- Через 2 дня по PublishedAt — сдаёмся (`PublishedAt > now - 2d` в query).
- В `GoszakupkiParser.EnrichFrom*` каждое поле через `??=` — данные со страницы поиска **не перезаписываются** null'ами.
- В `GoszakupkiParser` early return при `sections.Count == 0` — если страница пустая ("Информация не найдена"), ничего не трогаем.
- 223-ФЗ и 44-ФЗ имеют **разные шаблоны** страниц → две ветки: `EnrichFrom44` (`section__info`/`blockInfo__section`), `EnrichFrom223` (`common-text__title`/`common-text__value`/`registry-entry__*`/`price-block__*`). Роутинг по `tender.LawType`, который проставляется в `SearchPagesJob` по тексту в `header-top__title` (fallback по `/223/` в URL).
- 44-ФЗ ea615 (`/epz/order/notice/ea615/...`) парсится частично — другая вёрстка. Точечно дописать после MVP.

**Owned Entities.** `Customer`, `TenderProcedure`, `ContractPrice` хранятся в той же таблице `Tenders` через `OwnsOne`. Один SELECT тянет всё, нет JOIN'ов. EF считает owned entity == null, если все его поля null → запрос `Where(t => t.Customer == null)` работает как "не парсили HTML".

**IQueryable + пагинация.** `TenderService.GetTendersForUser(userId, profileId, page, pageSize)` → `PagedResult<Tender>`. profileId обязателен, IDOR-защита через `GetByIdForUser`. `ApplyFilters` — static, добавляет `Where` условно. Фильтрация и пагинация на уровне SQL.

**Singleton OpenAIClient + GptRuntime Semaphore(20).** Один клиент на всё приложение. Все вызовы к OpenAI идут через специализированные GPT-сервисы и общий `GptRuntime.Semaphore` — макс 20 параллельных, остальные ждут.

**Чат stateless.** История на клиенте (`flutter_secure_storage`), бэк не хранит. Каждый запрос фронт шлёт `{message, history[]}`. Бэк добавляет свой system prompt + history (берёт `TakeLast(20)`, игнорирует `system` от клиента — защита от prompt injection).

**Динамический профиль через чат.** `SearchProfile` — живой стейт, который меняет либо юзер вручную, либо GPT по итогам чата. Каждый чат-ход — GPT возвращает JSON `{reply, action, newFilters?}`. Если `action == updateFilters` → бэк перезаписывает `ParsedParams` (полная замена, без частичных слияний). Если `action == answer` → профиль не трогаем. Кнопки "Применить к профилю" нет — всё происходит автоматически.

**Универсальный vs персональный скоринг.**
- `TenderScore` (per-tender, persisted): `Profitability` (int 0-100), `Competition` (int 0-100), `Description`. Считает `ScoringJob` один раз. Используется как фильтр (`MinProfitability`).
- `PersonalTenderScore` (per-profile, persisted с ротацией): `WinChance` (int 0-100), `Reasoning`. Считается батчем на каждом ходу чата для топ-20 видимых тендеров. На каждом ходу — `DELETE WHERE ProfileId=X` + INSERT новых. Не используется как фильтр (для MVP).

**Готовность к мульти-источнику** (НЕ сделано). Архитектура поддерживает. Минимальная подготовка когда понадобится: добавить `Tender.Source`, `ParsedSearchParams.Sources`, составной уникальный индекс `(Source, ExternalId)`, отдельные папки `ExternalServices/Zakupki/`, `ExternalServices/B2BCenter/`.

---

## Стек

**Бэкенд:** ASP.NET Core (.NET 10), PostgreSQL + EF Core (с OwnsOne), Hangfire, OpenAI SDK напрямую через **OpenAI Platform** (`BaseUrl=https://api.openai.com/v1`, модель по умолчанию `gpt-4o-mini`), HtmlAgilityPack.
**Фронтенд:** Flutter, flutter_bloc, dio, go_router, flutter_secure_storage, firebase_messaging, url_launcher.
**Секреты:** `dotnet user-secrets` для локалки (`Jwt:Key`, `OpenAI:ApiKey`, `ConnectionStrings:DefaultConnection`). На проде — env-переменные.
**Деплой (НЕ сделано):** Российский VPS (Selectel / Yandex Cloud / TimeWeb / Beget) для бэка + Postgres, Firebase для push, Google Play + RuStore, ЮKassa. **Не Railway** — см. ниже про zakupki.gov.ru.

---

## Структура проекта

```
SmartTender/                              ← файлы сгруппированы по функциональным модулям (см. «Как это работает»):
                                            Feed, Scoring, DeepAnalysis, Search, Customers, Auth, Alerts, Saved,
                                            Billing, Health, Gpt, Platform. Namespace плоские (Фаза 1 реорга) —
                                            не обязаны совпадать с папкой; сборка и миграции не задеты.

  TenderAI.API/                           ← http://localhost:5033
    Program.cs                            ← DI, JWT, Hangfire, RateLimiter, OpenAIClient singleton
    Auth/                                 ← JWT-инфраструктура (handlers/настройка)
    Controllers/  (по модулям)
      Auth/  AuthController.cs            ← /api/auth/register, /login
      Search/
        SearchController.cs               ← /api/search/Create (создаёт профиль с пустыми фильтрами,
                                            настройка через чат), GetProfiles, PUT/DELETE {id:guid}
        GptController.cs                  ← /api/gpt/chat/{profileId} — оркестрация:
                                            ChatReply → save profile → top-20 тендеров → ScorePersonalBatch для Pro
      Feed/  TenderController.cs          ← /api/tenders/TendersFeed (PagedResult), /{id}
      Customers/  CustomerController.cs   ← /api/customers/{inn}. CustomerProfile + stats:
                                            Free — только база и statsLocked=true, Pro — полный анализ.
      Saved/  SavedController.cs          ← /api/storage/Save/{id:guid}, DELETE {id:guid}, GetSaved
      Alerts/  NotificationController.cs  ← /api/notifications/toggle (мастер-свитч на User)
      Health/  ParserController, ParserHealthController, HtmlDebugController, S3DebugController
                                          ← debug-эндпоинты + здоровье парсеров

  TenderAI.Core/
    Constants/  RegionMap.cs              ← static. NameToCode dict (85+ регионов РФ), GetCode()
    Utils/                                ← общие хелперы (напр. NormalizeTaxId для ИНН/КПП)
    Entities/  (по модулям)
      Feed/
        Tender.cs                         ← Id, ExternalId, SourcePlatform (first-party источник данных,
                                            не путать с ElectronicPlatform — там ЭТП проведения закупки.
                                            Default в БД "ЕИС zakupki.gov.ru"), Title, TenderType, RegionCode,
                                            Url, LawType, Stage, PublishedAt, UpdatedAt, DetailParsedAt, NationalRegime,
                                            BankingSupport, nav: Customer, TenderProcedure, ContractPrice,
                                            TenderScore, Lots, FinancialAssurance, Documents
        Customer.cs                       ← OWNED. Organization, PostalAddress, Location, ResponsiblePerson,
                                            Email, PhoneNumber, AdditionalInformation, Region, Inn, Ogrn, Kpp
        TenderProcedure.cs                ← OWNED. ApplicationStartAt, ApplicationDeadline, ProposalDate,
                                            DeterminingSupplierTime, ResultsLocation
        ContractPrice.cs                  ← OWNED. StartPrice (decimal?), Currency, IKZ
        ElectronicPlatform.cs             ← OWNED. ЭТП проведения закупки
        BidAssurance.cs                   ← OWNED. Обеспечение заявки: Required, Amount, Percent, Order, BankDetails
        ExecutionAssurance.cs             ← OWNED. Обеспечение исполнения контракта
        QualityWarranty.cs                ← OWNED. Гарантия качества
        ContractConditions / ContractExecution / ParticipantRequirements
                                          ← OWNED. Условия контракта / исполнение / требования к участнику
        FinancialAssuranceItem.cs         ← 1:N финансирование по годам/КВР
        TenderDocument.cs                 ← 1:N список документов закупки для UI (без скачивания в S3)
        TenderLot.cs                      ← 1:N лоты, ОКПД2/ОКВЭД2, количество, цена за ед., HasNationalRegime
        TenderPurchaseObject.cs           ← 1:N строки "Информация об объекте закупки" внутри лота:
                                            ОКПД2/КТРУ, наименование, ед., количество, цена за ед., стоимость
      Scoring/
        TenderScore.cs                    ← Profitability, Competition, Description + deep-поля:
                                            Summary, OverallScore, Recommendation, Confidence, ScoreBreakdown,
                                            Risks, RequirementsForBidder, DeepStatus, AttachmentsFingerprint
      DeepAnalysis/
        TenderAttachment.cs               ← скачанные файлы: S3Key, FileHash (SHA-256), soft-delete после анализа
        DailyTokenUsage.cs                ← счётчик GPT-расходов по дням (PG UPSERT ON CONFLICT)
      Search/
        SearchProfile.cs                  ← + Name, NotificationsEnabled (per-profile)
        PersonalTenderScore.cs            ← Id, ProfileId (FK), TenderId (FK), WinChance (int 0-100), Reasoning, CreatedAt.
                                            PER-PROFILE. Уникальный индекс (ProfileId, TenderId), каскад от SearchProfile/Tender.
      Customers/
        CustomerProfile.cs                ← Справочник заказчиков по ИНН (НЕ owned Customer внутри Tender — разные сущности).
                                            Парсится с /epz/organization/view, держит ОКВЭДы (JSON), ИКУ,
                                            ProfileSyncedAt, ContractsSyncedAt, SyncStatus. nav: Stats, Contracts.
        Contract.cs                       ← Лёгкая запись контракта (44-ФЗ) / договора (223-ФЗ).
                                            unique (LawType, RegistryNumber), CustomerInn (FK), SupplierInn,
                                            InitialPrice/FinalPrice/SavingsPercent (materialized), OkpdCode, Stage,
                                            ConcludedAt, IsTerminated, IsSmp, ProcurementMethod, LastSyncedAt.
                                            Намеренно БЕЗ ТЗ/документов/объектов закупки.
        CustomerProfileStats.cs           ← 1:1 с CustomerProfile (shared PK). Кеш агрегатов (TotalContracts,
                                            AvgSavingsPercent, UniqueSuppliersCount, TopSuppliersJson, TopOkpdJson)
                                            + AdvancedAnalyticsJson (snapshot v2) + AI (AiSummary, ReliabilityScore, RedFlagsJson).
      Auth/
        User.cs                           ← + DailyChatCount, ChatCountResetAt, IsPro, ProExpiresAt, NotificationsEnabled, TokenVersion
        EmailVerificationCode.cs          ← BCrypt-хэш email-кода, TTL 5 мин, попытки
      Alerts/  Alert.cs                   ← стандартная
      Saved/   SavedTender.cs             ← стандартная
      Billing/ Payment.cs                 ← стандартная
      Health/  ParserHealthSample.cs      ← окно метрик парсера, field coverage, issues, snapshot path
    DTOs/  (по модулям)
      Auth/        AuthResult, RegisterRequest (DataAnnotations), LoginRequest, SendCodeRequest, UserDTO, DeleteAccountRequest
      Search/      ParsedSearchParams (← Keywords, RegionCodes, Stage, LawType, MinProfitability, PriceFrom/To),
                   SearchProfileDTO, CreateSearchProfileDTO, UpdateSearchProfileDTO,
                   ChatMessageDTO (Role/Content), ChatRequestDTO (Message [MaxLength 250], History[]),
                   ChatActionResult, GptChatFilters, GptChatResponse, PersonalScoreDTO, PersonalScoreBatchResponse
      DeepAnalysis/ DeepAnalysisDTO, DocumentLink, DownloadResult, TextExtractionResult
      Customers/   CustomerAnalyticsDTO (← API-модель CustomerScreen, распакованные TopSuppliers/TopOkpd/RedFlags),
                   CustomerAnalyticsSnapshot (versioned v2), CustomerAiSummaryResult (← summary, reliabilityScore, redFlags, tokens)
      Alerts/      RegisterFcmTokenDto
      Health/      ParseResult<T>/ParseIssue (← единый контракт парсера: Success, category, Fields, Issues),
                   IParseResult, ParseIssueSeverity, ParseFailureCategory,
                   ParserFieldHealthStats, ParserHealthSnapshot, ParserIssueHealthStats, DatabaseSummary
      Platform/    PagedResult<T> (← Items, Page, PageSize, Total)
    Interfaces/  (по модулям, реализации в Infrastructure/Repositories|ExternalServices)
      Auth/        IUserRepository, IEmailVerificationCodeRepository, IEmailSender, ICaptchaValidator
      Feed/        ITenderRepository (← GetById, Query()→IQueryable), ITenderDocumentRepository
      Search/      ISearchRepository (← IDOR GetByIdForUser), IPersonalScoreRepository (← ReplaceForProfile)
      Scoring/     IScoreRepository
      Alerts/      IAlertRepository, IPushSender
      Saved/       ISavedRepository
      Customers/   ICustomerProfileRepository, IContractRepository, ICustomerProfileStatsRepository
      DeepAnalysis/ IAttachmentStorage, IDocumentDownloader, IDocumentTextExtractor, ITokenUsageTracker
      Health/      IParserHealthMonitor (← Report, GetSnapshots, DrainSamples)
    Services/  (по модулям)
      Auth/      AuthService (← Register создаёт default профиль, Login, JWT 7д), EmailVerificationService, InvalidCodeException
      Search/    SearchProfileService (← CRUD + auto-recreate default), TenderService (← GetTendersForUser, ApplyFilters static)
      Saved/     SavedService (← Add с Exists check, Delete, GetByUserId)
      Customers/ ProcurementMethodClassifier (← competitive/soleSupplier/unknown по тексту способа закупки)
      Gpt/  (shared GPT)
        GptRuntime                        ← SemaphoreSlim(20), JsonSerializerOptions, helper выбора модели из OpenAI:* config
        GptJson                           ← общие хелперы парсинга GPT-JSON
        GptService                        ← backward-compatible facade. Новую GPT-логику сюда не добавлять.
        TenderAnalysisGptService          ← ScoreTender + DeepAnalyze (+ блок "ИСТОРИЯ ЗАКАЗЧИКА")
        TenderChatGptService              ← ChatReply (JSON {reply, action, newFilters}) + ScorePersonalBatch (топ-20 для Pro)
        CustomerAiSummaryGptService       ← GPT-портрет заказчика {summary, reliabilityScore, redFlags}
        CustomerAnalyticsPromptBuilder / CustomerAiSummaryPromptBuilder / DeepAnalysisCustomerHistoryPromptBuilder
                                          ← сборка компактных summary заказчика для разных GPT-вызовов

  TenderAI.Infrastructure/
    Database/
      AppDbContext.cs                     ← OwnsOne (Customer, TenderProcedure, ContractPrice, ElectronicPlatform,
                                            ContractExecution, ParticipantRequirements, ContractConditions,
                                            BidAssurance, ExecutionAssurance, QualityWarranty).
                                            DbSet: TenderLots, TenderPurchaseObjects, FinancialAssuranceItems, TenderDocuments,
                                            TenderAttachments, DailyTokenUsages, CustomerProfiles, Contracts, CustomerProfileStats.
                                            Unique index ExternalId. FK indexes (Alert, SavedTender, SearchProfile, TenderScore).
                                            Unique composite PersonalTenderScores (ProfileId, TenderId).
                                            Cascade User→SearchProfile, SearchProfile/Tender→PersonalTenderScore.
                                            Customer Analytics: CustomerProfile.Inn unique + AlternateKey (FK от Contract),
                                            CustomerProfile→Stats 1:1 shared PK, CustomerProfile→Contract 1:N (FK по Inn),
                                            Contract.(LawType, RegistryNumber) unique, индексы (CustomerInn, ConcludedAt)/LastSyncedAt/Stage.
                                            ParserHealthSamples: индексы (ParserName, WindowEnd), CreatedAt.
    Migrations/                            ← миграции EF (RestructureTenderWithOwnedEntities, AddSavedTenders,
                                            ConfigureRelationshipsAndIndexes, AddTenderDetailParsedAt,
                                            AddCustomerAdvancedAnalytics, AddContractProcurementMethod, ...).
                                            Namespace модулей не меняли → перекладка миграции не задела.
    Storage/  S3AttachmentStorage.cs      ← Selectel S3 (AWSSDK.S3, ru-7), singleton. Используется DeepAnalysis.
    Repositories/  (по модулям: Auth · Feed · Search · Scoring · Alerts · Saved · Customers — реализации Interfaces)
    Services/Customers/
      CustomerStatsCalculator.cs          ← static. Calculate(profileId, contracts, nowUtc) → CustomerProfileStats.
                                            In-memory агрегация (один проход + GroupBy Top-5). AI-поля не трогает.
      CustomerAdvancedStatsCalculator.cs  ← static. Снимок аналитики v2: динамика, разбивки по законам/типам/способам,
                                            гистограмма снижения НМЦ, поставщики, ОКПД. Принимает (contracts, tenders) —
                                            tenders пока []. AI-поля не трогает.
      CustomerAiSummaryService.cs         ← wrapper над CustomerAiSummaryGptService + ShouldRegenerate(delta/anomaly).
    ExternalServices/
      Sources/Goszakupki/                 ← парсеры ЕИС (группировка по источнику; задел под мульти-источник)
        GoszakupkiParser.cs               ← EnrichTender(Tender, html) — роутер по LawType. EnrichFrom44/EnrichFrom223
                                            (разные селекторы), всё через ??= (не перезатирают данные поиска),
                                            early return при пустых sections. Доп. 44-ФЗ: фин.обеспечение, требования,
                                            условия, нацрежим, обеспечения, гарантия, банк.сопровождение.
                                            ExtractLots + ExtractDocumentLinks. ParseDecimal (HtmlEntity.DeEntitize), ParseDate.
        GoszakupkiSearchCardParser.cs     ← карточки extendedsearch/results.html → базовые поля для ленты/скоринга.
        GoszakupkiSearchEmptyDetector.cs / GoszakupkiText.cs  ← хелперы (пустая страница / нормализация текста)
        Parsing/                          ← шаблонные парсеры (IZakupkiTemplateParser, ZakupkiTemplateParserCatalog,
                                            Zakupki44TemplateParsers, Zakupki223CommonParser, ZakupkiTemplate)
        CustomerOrganizationParser.cs     ← /epz/organization/view{44,223}/info.html → ParseResult<CustomerProfile>
        Contracts44ListParser.cs / Contracts223ListParser.cs  ← реестр контрактов по customerInn → ParseResult<List<Contract>>
        Contract44DetailParser.cs / Contract223DetailParser.cs ← деталь контракта/договора (Supplier, ProcurementMethod, ОКПД, даты)
      DeepAnalysis/
        DocumentDownloader.cs             ← стриминговая загрузка файлов (AddHttpClient, проверка размера)
        DocumentTextExtractor.cs          ← извлечение текста PDF/DOCX/XLSX (+OCR-флаг для сканов)
        DeepAnalysisAggregator.cs         ← формула total/overall/recommendation (в C#, не GPT)
        AttachmentsFingerprintCalculator.cs ← SHA-256 от отсортированных хэшей (кеш анализа)
        TokenUsageTracker.cs              ← PG UPSERT расходов в DailyTokenUsage
      Health/
        ParserHealthMonitor.cs            ← собирает ParseResult со всех парсеров (Report/GetSnapshots/DrainSamples)
        ParseCoverage.cs                  ← подсчёт field coverage
        FileRawHtmlStore / IRawHtmlStore / RawHtmlSnapshot   ← сырые HTML-снапшоты на диск
        FileParserHtmlSnapshotStore / IParserHtmlSnapshotStore ← снапшоты страниц парсера
      Auth/
        SmtpEmailSender.cs                ← Yandex SMTP (email-коды)
        CloudflareTurnstileValidator.cs   ← проверка Turnstile-токена
      Alerts/
        PushSender.cs                     ← push-уведомления (Firebase, в планах)
    Jobs/  (по модулям)
      Feed/
        SearchPagesJob                    ← HTTP к extendedsearch/results.html (HTML-поиск, не RSS). Два запроса за тик
                                            (?fz44=on / ?fz223=on), все стадии, recordsPerPage=_10 (dev, прод _100),
                                            sortBy=UPDATE_DATE. Карточки .search-registry-entry-block → Title, Stage, TenderType,
                                            Customer.Organization, ContractPrice.StartPrice, Currency, PublishedAt, UpdatedAt.
                                            LawType из header-top__title. Дедуп GroupBy(ExternalId). AddHttpClient<>, UA, timeout 30s.
        HtmlParseJob                      ← Query: Customer.Email==null AND Customer.Organization!=null AND свежие.
                                            Take(30), GET, EnrichTender, 500мс delay, [DisableConcurrentExecution]. AddHttpClient<>.
        LotsParseJob                      ← */10. 223-ФЗ lot-list / синтез лота для 44-ФЗ. Выборка по LotsParsedAt==null,
                                            по завершении проставляет LotsParsedAt (one-shot, без зацикливания).
        DocumentLinksParseJob             ← */10. TenderDocuments для UI; requeue DeepAnalysisJob(force), если документы
                                            появились у skipped-тендера.
        UpdateCheckJob                    ← 0 * * * *. Проверяет "Обновлено", forceReanalyze при изменениях.
      Scoring/
        ScoringJob                        ← */10. Query Title!=null AND !TenderScores.Any. Take(50), ScoreTender (0-100),
                                            batch SaveChanges, [DisableConcurrentExecution]. UNIVERSAL only.
      DeepAnalysis/
        DeepAnalysisEnqueueJob            ← */30. DeepStatus null/failed_budget/waiting_customer_stats + Profitability>=min → pending → enqueue.
        DeepAnalysisJob                   ← скачивает документы → S3 → текст → GPT DeepAnalyze → deep-поля TenderScore.
      Customers/
        UpsertCustomerJob                 ← on-demand по ИНН. Парсит view44/view223, upsert CustomerProfile, репорт в ParserHealth.
                                            После успеха/not_found enqueue CustomerContractsParseJob (44 и 223) для валидного ИНН.
        CustomerContractsParseJob         ← on-demand Run(inn, lawType). Pagination до MaxPagesPerLaw, recordsPerPage=50,
                                            incremental stop, лимит ConcludedAt>now-3y. AutomaticRetry(1).
        ContractDetailParseJob            ← */10. Take(30) Contract с DetailsParsedAt==null. 2 HTTP (common+payment /
                                            contract-info+subject), delay 2с. Look-up InitialPrice в Tenders. Computed SavingsPercent.
                                            В конце enqueue CustomerStatsRecalcJob по каждому ИНН.
                                            (+ recurring RunProcurementMethodBackfill — заполняет Contract.ProcurementMethod у старых)
        CustomerStatsRecalcJob            ← on-demand Run(inn). Чистая БД-job: контракты → CustomerStatsCalculator +
                                            CustomerAdvancedStatsCalculator → Upsert. При delta/anomaly enqueue CustomerAiSummaryJob.
        CustomerAiSummaryJob              ← on-demand Run(profileId). Профиль+stats+sample, budget guard 80%,
                                            CustomerAiSummaryService, пишет только AI-поля, учитывает токены.
        CustomerContractsRefreshJob       ← 0 3 * * *. Устаревшие CustomerProfile → enqueue CustomerContractsParseJob(44/223).
      Auth/
        EmailCodeCleanupJob               ← */10. Чистит просроченные email-коды.
        ForceLogoutPushJob                ← принудительный logout сессий (TokenVersion / single-session).
      Alerts/
        NotificationJob                   ← */5. Активные профили + alerts в HashSet, ApplyFilters per-profile, batch newAlerts.
      Health/
        ParserHealthFlushJob              ← */5. Сбрасывает IParserHealthMonitor в ParserHealthSamples.
        ParserHealthAlertJob              ← */5. Email warning при transport/structural/semantic деградации.
        ParserSnapshotsCleanupJob         ← 0 4 * * *. Чистит снапшоты парсера, оставляя последние N.
```

**Hangfire recurring jobs** (Program.cs):
- `search-pages` — */5 мин (раньше `rss-parser` */3 мин, заменён)
- `notifications` — */5 мин
- `scoring` — */10 мин
- `html-parse` — */5 мин
- `email-code-cleanup` — */10 мин
- `deep-analysis-enqueue` — */30 мин
- `update-check` — 0 * * * *
- `lots-parse` — */10 мин
- `document-links` — */10 мин
- `parser-health-flush` — */5 мин
- `parser-health-alert` — */5 мин
- `parser-snapshots-cleanup` — 0 4 * * *
- `contract-detail-parse` — */10 мин (Блок 3.2)
- `contract-procurement-method-backfill` — */10 мин (Customer Analytics v2:
  точечно заполняет `Contract.ProcurementMethod` у старых уже обработанных контрактов)
- `customer-contracts-refresh` — 0 3 * * * (Блок 5)

---

## Что работает (Postman-протестировано на живых данных)

**Auth:** `POST /send-code` (двухэтапная регистрация: email-код через Yandex SMTP `SmartTenderAI@yandex.com`, BCrypt-хэш кода в БД, TTL 5 мин, 5 попыток, cooldown 60 сек, Cloudflare Turnstile на эндпоинте), `POST /register` (требует `code`, создаёт default profile, возвращает JWT 7 дней), `POST /login`. Hangfire job `email-code-cleanup` каждые 10 мин чистит просроченные.
**Search profiles:** `POST /Create` (создаёт с пустыми фильтрами — настраивается через чат), `GET /GetProfiles`, `PUT /{id}`, `DELETE /{id}` (auto-recreate "Все тендеры").
**Tenders:** `GET /TendersFeed?profileId=&page=&pageSize=` → `PagedResult<Tender>`. `GET /{id}`.
**Notifications:** `POST /toggle` (мастер-свитч).
**GPT chat:** `POST /chat/{profileId}` — оркестрация: ChatReply → save profile → top-20 тендеров → персональный скор для Pro → `ChatActionResult` (rate-limit 5/мин, Free 5/день). Исторически протестировано вживую через ProxyAPI; текущий провайдер — прямой OpenAI Platform. GPT корректно различает `action=answer` (просто отвечает, спрашивает уточнения) и `action=updateFilters` (обновляет ParsedParams). На примере "Покажи тендеры на ремонт зданий в Москве до 5 миллионов" → `keywords=["ремонт зданий"], regionCodes=["77"], priceTo=5000000`.
**Saved:** `POST /Save/{id}`, `DELETE /{id}`, `GET /GetSaved` (с Include Tender).
**Search pipeline:** `SearchPagesJob` тащит реальные данные с zakupki.gov.ru (HTML-страница поиска, раз в 5 минут, сейчас dev-режим `recordsPerPage=_10` на каждый закон со всеми стадиями; перед продом поднять до `_100`), сразу заполняет основные поля. `HtmlParseJob` догоняет детали (Email, телефон, адрес, даты, метаданные 44/223-ФЗ) когда детальная страница тендера становится доступна.
**Универсальный AI-скоринг:** `ScoringJob` оценивает тендеры через `gpt-4o-mini`. Стоимость ~0.027 коп / тендер. Оценки разнообразные (Profitability 30-80, Competition 10-80), описания осмысленные.
**Deep Analysis:** `DeepAnalysisEnqueueJob` + `DeepAnalysisJob` + S3 + `DocumentTextExtractor` + `TokenUsageTracker` работают как отдельный pipeline. `DocumentLinksParseJob` отдельно наполняет вкладку "Документы" в UI и requeue'ит deep analysis для тендеров, которые раньше были `skipped` из-за отсутствия документов.
**Flutter:** `TendersScreen`, `TenderScreen`, `SavedTendersScreen`, `ChatScreen`, `ProfileScreen`, `AccountScreen`, `LoginScreen`, `RegisterScreen`, `SplashScreen`, нижняя навигация через `HomeScreen`. Чат хранит историю в `flutter_secure_storage` через `ChatCache`, умеет обновлять профиль и перезагружать ленту.
**Hangfire dashboard:** `/hangfire` (TODO: закрыть авторизацией).

---

## Что НЕ реализовано

**Бэкенд:**
- Middleware для ошибок (единый формат 500)
- Refresh tokens / logout / revoke (JWT 7 дней — костыль)
- Централизованный helper/фильтр `IsUserPro` / `[ProOnly]` (сейчас проверки разбросаны точечно)
- ForwardedHeaders middleware (для реального IP за прокси)
- Endpoint `POST /api/search/{id}/toggle-notifications` (per-profile)
- Free/Pro проверки в endpoints (чат-лимит и request-reanalysis уже есть, остальные места ещё нет)
- 44-ФЗ ea615 шаблон (`/epz/order/notice/ea615/...`) парсится частично — нужна отдельная ветка в HtmlParser
- ЮKassa, Firebase push

**Фронтенд:**
- Готово: TendersScreen с пагинацией/фильтрами/профилями, TenderScreen, TenderCard, SavedTendersScreen, ChatScreen, ProfileScreen, AccountScreen, Login/Register/Splash, swipe-to-save через Dismissible, AppBar bookmark-кнопка.
- Частично: Settings закрыт через AccountScreen (тема, logout, глобальные уведомления), но отдельного полноценного SettingsScreen нет.
- Не начато/не завершено: OnboardingScreen, PaywallScreen, полноценный billing/paywall UX, push-permissions/onboarding, финальная полировка дизайна и текстов.

---

## Технические заметки

- .NET 10, PostgreSQL `tenderai`, JWT BCrypt 7 дней
- DI: `OpenAIClient` — Singleton (`OpenAI:BaseUrl`, default `https://api.openai.com/v1`; ключ `OpenAI:ApiKey` из user-secrets/env); `HtmlParseJob` и `SearchPagesJob` через `AddHttpClient<>`; всё остальное — Scoped
- JWT key — минимум 32 символа (256 бит) для HS256, иначе `IDX10720`. Хранится в `dotnet user-secrets`, ключ `Jwt:Key`. Сгенерировать: `openssl rand -base64 48`.
- Команды миграций: `dotnet ef migrations add NAME --project TenderAI.Infrastructure --startup-project TenderAI.API`
- **HtmlParser таймзоны:** игнорирует `(МСК+N)`. Время хранится с пометкой UTC, но фактически смещено. Для сортировки норм. На MVP допустимо.
- **HtmlAgilityPack `InnerText` НЕ декодирует numeric entities** (`&#8381;` → ₽). Используем `HtmlEntity.DeEntitize(...)` в `ParseDecimal`. Без этого `&#8381;` оставлял "8381" в строке цены и портил парсинг.
- **Race condition между HtmlParseJob и ScoringJob:** в `ScoringJob` обязательное условие `Title != null` — иначе GPT получит пустую строку и поставит 0/0.

---

## Freemium модель

| Функция | Free | Pro (699 руб/мес) |
|---|---|---|
| Профилей поиска | 1 | 10 |
| AI оценка | универсальная | универсальная **+ персональная** |
| Чат с GPT | 5/день | без ограничений |
| История | 7 дней | 90 дней |
| Регионов | 1 | Все |
| Площадки (после релиза) | только госзакупки | + коммерческие |

---

## TODO

### 🎯 Глобальный план до релиза

1. **Динамический профиль через чат + персональный скоринг для Pro**

   *Принцип:* юзер пишет в чате → GPT решает (a) обновить фильтры профиля, (b) ничего не трогать. Полная замена фильтров (без частичных слияний). Персональный скор для Pro — считается батчем для топ-20 видимых тендеров на каждом чат-ходу, перезаписывается полностью.

   ✅ Бэк (Этапы 1-4) **протестирован вживую через ProxyAPI; после 02.06.2026 провайдер переключён на OpenAI Platform** — `POST /api/gpt/chat/{profileId}` корректно различает `answer` и `updateFilters`, GPT возвращает структурный JSON, оркестрация в endpoint работает.

   - [x] **Этап 1 — фундамент**
     - [x] `TenderScore`: убрать `WinChance`, переименовать `Reasoning` → `Description`, `Profitability/Competition` → `int 0-100`.
     - [x] `PersonalTenderScore` сущность: `(ProfileId, TenderId)` уникальный, каскад.
     - [x] `ParsedSearchParams.MinProfitability (int?)`.
     - [x] `TenderService.ApplyFilters`: фильтр `MinProfitability`, починены `PriceFrom/To`.
     - [x] Миграция `AddPersonalScoreAndProfitabilityToInt` применена.

   - [x] **Этап 2 — структурный ответ от GPT в чате**
     - [x] `ChatActionResult` DTO: `{Reply, ProfileUpdated, NewFilters, Tenders?, Scores?}`.
     - [x] `BuildChatSystemPrompt` переписан: GPT возвращает JSON `{reply, action, newFilters?}`. Полная замена фильтров; `action=answer` не трогает профиль.
     - [x] `ChatReply` парсит JSON через приватный `GptChatResponse`, ResponseFormat=JsonObject.
     - [x] `ScoreTender` промпт на числа 0-100 со шкалами.

   - [x] **Этап 3 — персональный скоринг**
     - [x] `PersonalScoreDTO` (in-memory): `TenderId, WinChance, Reasoning`.
     - [x] `IPersonalScoreRepository` + `PersonalScoreRepository`: `ReplaceForProfile` в транзакции (`ExecuteDelete` + `AddRange` + `Commit`), `GetByProfileAndTender`, `GetByProfile`.
     - [x] `TenderChatGptService.ScorePersonalBatch`: один батч-вызов GPT, JSON-обёртка `{scores: [...]}`, до 20 саммари тендеров (Title, Price, Customer, Region, Stage, Deadline).
     - [x] `BuildPersonalScoreSystemPrompt` со шкалой WinChance.
     - [x] DI регистрация в `Program.cs`.

   - [x] **Этап 4 — оркестрация в endpoint /chat**
     - [x] `POST /api/gpt/chat/{profileId}` оркестрирует: ChatReply → save profile → GetTendersForUser top-20 → для Pro `ScorePersonalBatch` + `ReplaceForProfile` → возврат полного `ChatActionResult`.
     - [x] Удалены `/apply` endpoint, `ApplyChatToProfile`, `BuildApplySystemPrompt`, `ChatHistoryDTO`.
     - [x] Free vs Pro: `Scores = null` для Free.

   - [x] **Этап 5 — фронт-интеграция Flutter**
     - [x] `ChatScreen`: UI чата, `ChatCache`/`flutter_secure_storage`, отправка `POST /api/gpt/chat/{profileId}` с `{message, history}`.
     - [x] Парсинг `ChatActionResult`: `profileUpdated` → `feedReloadNotifier`, `scores[]` → `personalScoresNotifier`, `filtersSummary`/`noResults` показываются в чате.
     - [x] `TendersScreen` передаёт `initialProfile` в чат и prewarm'ит историю.

2. **Frontend — модели и базовые экраны** (✅ в основном готово)
   - [x] Модели: `Customer`, `TenderProcedure`, `ContractPrice`, `PersonalScore`, `PagedResult<T>`.
   - [x] `TenderScore`: `Profitability/Competition` → `int?`, `description` вместо `reasoning`, без `winChance`.
   - [x] `Tender`: вложенные `customer`, `tenderProcedure`, `contractPrice`.
   - [x] `TenderCard`: цвета по числу (red/orange/green), форматирование цены и даты, опциональный блок "Ваш шанс" для Pro.
   - [x] `TenderScreen`: детальный просмотр, отдельные блоки "AI-оценка" и "Ваша оценка", inline-форматирование без `intl`.
   - [x] `TenderService.getTenders`: возвращает `PagedResult<Tender>`, обязательный `profileId`, параметры `page`/`pageSize`.
   - [x] `TendersScreen`: infinite scroll через `ScrollController`, фильтры через BottomSheet, переключение профилей через клик по AppBar.
   - [x] `SavedService`: `save`, `delete`, `getSaved` (распаковка `s['tender']`).
   - [x] `SavedTendersScreen`: список сохранёнок, `Dismissible` справа налево → удалить.
   - [x] AppBar bookmark-иконка → `SavedTendersScreen`.
   - [x] `Dismissible` слева направо в ленте → save + Snackbar с Undo.

3. **Frontend — оставшиеся экраны**
   - [x] **ChatScreen** (основной): UI чата, история в `flutter_secure_storage`, отправка `POST /api/gpt/chat/{profileId}` с `{message, history}`. Парсинг `ChatActionResult`: если `profileUpdated` → обновить ленту в global state; `scores[]` сопоставляются через `Map<tenderId, PersonalScore>`.
   - [x] **LoginScreen / RegisterScreen** — базовые экраны авторизации есть, включая email-code flow.
   - [ ] **OnboardingScreen** — первый запуск, объяснение приложения.
   - [x] **SearchProfilesScreen / ProfileScreen** — CRUD профилей (создать/удалить, выбрать активный) реализован как `ProfileScreen`.
   - [ ] **SettingsScreen / AccountScreen** — частично: глобальный toggle уведомлений, тема и logout есть в `AccountScreen`; отдельного SettingsScreen и всех будущих настроек пока нет.
   - [ ] **PaywallScreen** — окно оплаты Pro подписки (после YuKassa).
   - [ ] Полировка дизайна: базовая светлая/тёмная тема есть, но финальная дизайн-полировка и тексты перед релизом ещё нужны.

4. **Тестирование**
   - [ ] E2E: register → создать профиль → лента → чат меняет фильтры → сохранить тендер.
   - [ ] Edge cases: 401, 403, 429, 502, отключение интернета, GPT вернул битый JSON.
   - [ ] Push (когда Firebase будет).

5. **После релиза — масштабирование на другие площадки**
   - [ ] Поле `Tender.Source` + миграция
   - [ ] Составной уникальный индекс `(Source, ExternalId)`
   - [ ] `ParsedSearchParams.Sources` + фильтр в `ApplyFilters`
   - [ ] Реструктура `ExternalServices/Zakupki/`, `ExternalServices/B2BCenter/`, ...
   - [ ] Свой Hangfire job на каждый источник
   - [ ] На фронте: фильтр по площадке + бейдж источника на карточке (виджет уже принимает `showSourceBadge`)
   - [ ] **Юридический аудит** перед коммерческими площадками (B2B-Center и т.д. могут запрещать парсинг в ToS)

6. **✅ Глубокий анализ тендеров (Deep Analysis) — РЕАЛИЗОВАНО (15-16.05.2026)**

   Полный pipeline работает на проде на реальных данных. Pro-фича, сейчас доступна всем (Pro-проверка добавится отдельной задачей в разделе 9 ниже).

   ### Архитектура pipeline

   `SearchPagesJob → HtmlParseJob → ScoringJob → DeepAnalysisEnqueueJob (раз в 30 мин) → DeepAnalysisJob → S3 → текст → GPT → TenderScore.* (deep-поля)`

   Параллельный UI-pipeline документов: `DocumentLinksParseJob → documents.html → HtmlParser.ExtractDocumentLinks → TenderDocuments`. Если `DeepAnalysisJob` раньше поставил `DeepStatus=skipped` из-за отсутствия документов, а `DocumentLinksParseJob` позже нашёл ссылки, он requeue'ит `DeepAnalysisJob(forceReanalyze=true)` и переводит score в `pending`.

   ### Что в БД

   - **`TenderScore`** расширена deep-полями: `Summary, OverallScore (Metacritic 0-100), Recommendation (participate|skip|review), Confidence, ScoreBreakdown (JSON), TechnicalRequirements (JSON), Risks (JSON), RequirementsForBidder (JSON), DeepStatus, DeepAnalyzedAt, AttachmentsFingerprint, TokensUsed`.
   - **`TenderAttachment`** — таблица скачанных файлов: `Id, TenderId (FK), FileName, OriginalUrl, S3Key (nullable после удаления), FileHash (SHA-256), FileSize, ContentType, DownloadedAt, DeletedAt`. Каскад от Tender. Индекс `(TenderId, DeletedAt)`. Soft-delete после анализа.
   - **`DailyTokenUsage`** — счётчик расходов: `Date (PK), TokensIn, TokensOut, EstimatedCostRub, DeepAnalysisCount, UpdatedAt`. Атомарный UPSERT через PG `ON CONFLICT ... DO UPDATE`.
   - **`TenderLot`** — лоты тендера (1:N): `Id, TenderId (FK), LotNumber, LotExternalId, Title, StartPrice, Currency, IsCentralized, OkpdCode+Description, OkvedCode+Description, CreatedAt, UpdatedAt`. Legacy-поля объекта закупки пока остаются для совместимости с UI/DeepAnalysis. Каскад. Индексы `(TenderId, LotNumber) unique`, `OkpdCode`. Навигация `Tender.Lots`.
   - **`TenderPurchaseObject`** — строки таблицы "Информация об объекте закупки" внутри лота: `PositionNumber, OkpdCode, KtruCode, Name, Unit, Quantity, PricePerUnit, Cost, DetailedDescription, HasNationalRegime`. Для 44-ФЗ заполняется из `common-info.html`; первый объект дублируется в legacy-поля `TenderLot`.
   - **`TenderDocument`** — список документов закупки для отображения в UI: `FileName, OriginalUrl, ContentType, Section, Description, FetchedAt`. Не скачивается в S3 и не заменяет `TenderAttachment`.
   - **Официальные метаданные**: `BidAssurance`, `ExecutionAssurance`, `QualityWarranty`, `ContractConditions`, `ContractExecution`, `ParticipantRequirements`, `NationalRegime`, `BankingSupport`, `FinancialAssurance`, `TenderProcedure.ResultsLocation`, `TenderLot.HasNationalRegime`.

   ### Хранилище файлов

   **Selectel S3** (pool `ru-7`, bucket `tenderai-attachments`). Подключение через `AWSSDK.S3` с `ServiceURL=https://s3.ru-7.storage.selcloud.ru`, `ForcePathStyle=true`, `AuthenticationRegion=ru-7`. Конфиг в user-secrets `S3:*`. Yandex Object Storage от которого отказались — требовал минимум 5000₽ депозита для верификации.

   ### Ключевые архитектурные решения (по факту разработки)

   1. **Scoring через формулу в C#, не GPT.** GPT возвращает только компоненты (`marginPotential, customerReliability, executionSimplicity, expectedBidders, requirementsStrictness, regionalAvailability`) и `confidence`. **`DeepAnalysisAggregator.FillAggregates`** считает `profitability.total`, `competition.total`, `overallScore` и `recommendation` детерминированно. Причина: GPT плохо считает арифметику и всем тендерам ставил `OverallScore=75`. После переноса формулы в код — числа разнообразные (53/56/61/72/...).

   2. **Метацentric-формула OverallScore:** `Profitability·0.55 + (100-Competition + RequirementsStrictness·0.5)·0.30 + Confidence·0.15 − штрафы за риски`. Штрафы: legal high=-15, commercial high=-12, deadlines/technical high=-8, documentation high=-5, medium=-3 каждый (max -10).

   3. **`temperature=0.6`** (поднята с 0.3). Промпт построен на признаках (LOW/MID/HIGH с конкретными критериями), не на числовых диапазонах. Явно запрещены круглые числа (`70/80/85`).

   4. **Лоты передаются в GPT** через `BuildLotsBlock` в user-message. GPT учитывает ОКПД для маржинальности/конкуренции, в `summary` упоминает самый привлекательный лот при мульти-лотовых тендерах. Per-lot scoring **не делаем** (один OverallScore на тендер).

   5. **Двойная защита от лишних трат:**
      - **Ранний budget guard** в `DeepAnalysisJob.Run` (до скачки файлов) — экономит S3 трафик.
      - **Кеш по `AttachmentsFingerprint`** (после скачки, до GPT) — если идентичный набор файлов уже анализирован на другом тендере, копируем поля без вызова GPT (`TokensUsed=0`).
      - **Поздний budget guard** на случай параллельного исчерпания лимита.
      - **failed_budget** статус возвращает тендер в очередь EnqueueJob'ом на следующий день.

   6. **Fallback на split токенов:** OpenAI SDK/провайдер иногда может вернуть `Usage.InputTokenCount/OutputTokenCount` как null. При null'е восстанавливаем из total пропорцией 85/15.

   7. **`[DisableConcurrentExecution]` НЕ применён** к `DeepAnalysisJob.Run` — он блокирует все вызовы по имени метода (даже с разными tenderId), создавая глобальное узкое место. Параллелизм ограничен `GptRuntime.SemaphoreSlim(20)`.

   8. **`forceReanalyze=true`** параметр для UpdateCheckJob. При совпадении нового fingerprint со старым — GPT не вызываем, обновляем только `DeepAnalyzedAt`.

   9. **Парсер lot-list 223-ФЗ:** таблица `table.table.mb-0 > tbody > tr:not(.hidden-tr)`. Для 44-ФЗ ea20 синтезируем 1 лот из таблицы объекта закупки на `common-info.html`: ОКПД2, единица, количество, цена за единицу, характеристики, признак нацрежима.

   10. **Официальные метаданные в DeepAnalyze.** `TenderAnalysisGptService.BuildTenderFactsBlock` добавляет в user-message поля с карточки zakupki (обеспечения, сроки, нацрежим, требования, финансирование). В промпте указано, что эти данные точнее документов при противоречии.

   ### Сервисы и Hangfire jobs

   **Сервисы** (`TenderAI.Infrastructure/ExternalServices/`):
   - `S3AttachmentStorage` (Singleton, AWSSDK.S3 под Selectel)
   - `DocumentDownloader` (через `AddHttpClient<>`, отдельный UA, стриминговая загрузка с проверкой размера)
   - `DocumentTextExtractor` (Singleton, поддержка PDF/DOCX/XLSX, OCR-флаг для сканов)
   - `TokenUsageTracker` (Scoped, PostgreSQL UPSERT для атомарной записи)
   - `DeepAnalysisAggregator` (статический, формула total/overall/recommendation)
   - `AttachmentsFingerprintCalculator` (статический, SHA-256 от отсортированных хэшей)

   **Jobs:**
   - `DeepAnalysisJob` — on-demand, через `BackgroundJob.Enqueue<>`. 5 ретраев с задержкой 5/15/30/60/120 мин
   - `DeepAnalysisEnqueueJob` — recurring `*/30 * * * *`, подбирает тендеры `DeepStatus IN (null, 'failed_budget', 'waiting_customer_stats')` + `Profitability >= MinProfitability`, помечает `pending`, enqueue'ит DeepAnalysisJob
   - `UpdateCheckJob` — recurring `0 * * * *`, проверяет «Обновлено» с common-info, при изменении enqueue'ит `DeepAnalysisJob(force: true)`
   - `LotsParseJob` — recurring `*/10 * * * *`, парсит лоты для тендеров с `LotsParsedAt == null`,
     по завершении проставляет `Tender.LotsParsedAt` (one-shot на тендер, без зацикливания)
   - `DocumentLinksParseJob` — recurring `*/10 * * * *`, парсит вкладку documents.html для UI и requeue'ит deep analysis, когда документы появились после `skipped`

   ### API endpoints

   - `GET /api/tenders/{id}` — возвращает Tender со всеми полями TenderScore + lots[] (Include в `TenderRepository`)
   - `GET /api/tenders/TendersFeed` — paginated лента с теми же полями
   - `POST /api/tenders/{id}/request-reanalysis` — Pro-only, rate-limit policy `"reanalysis"` (5/день per user), enqueue DeepAnalysisJob с `forceReanalyze=true`

   ### Frontend (Flutter)

   Модели расширены: `TenderScore` парсит JSON-строки бэка (`scoreBreakdown, risks, requirementsForBidder, technicalRequirements`) в типизированные подмодели (`ScoreBreakdown, ScoreDetail, ComponentScore, RiskItem, BidderRequirement`). Новые модели: `TenderLot`, `TenderDocument`, `BidAssurance`, `ExecutionAssurance`, `QualityWarranty`, `FinancialAssuranceItem`; `Tender` содержит `lots`, `documents`, `financialAssurance`.

   `TenderScreen` секции (сверху вниз):
   1. Customer + Price
   2. **РЕКОМЕНДАЦИЯ** — большая плашка с цветом по диапазону (зелёный 70+, оранжевый 30-69, красный <30), число OverallScore, label, confidence, дата анализа
   3. **СВОДКА** (Summary) — плотный текст
   4. AI-оценка (быстрая)
   5. **РАЗБОР AI-ОЦЕНКИ** — компоненты с прогресс-барами и reasoning
   6. Персональный прогноз (для Pro)
   7. **РИСКИ** — список с цветной иконкой severity + label категории
   8. **ТРЕБОВАНИЯ К УЧАСТНИКУ** — чек-лист с пометкой «критично»
   9. **ТЕХНИЧЕСКИЕ ТРЕБОВАНИЯ** — буллет-список
   10. **МЕТАДАННЫЕ ЗАКУПКИ** — финансирование, нацрежим, обеспечение заявки/контракта, гарантия
   11. **ДОКУМЕНТЫ ЗАКУПКИ** — список ссылок с открытием через `url_launcher`
   12. **ЛОТЫ ТЕНДЕРА** — карточки с бейджем «Лот N», ценой, ОКПД2/ОКВЭД2, количеством, ценой за единицу, нацрежимом
   13. Детали закупки

   Все deep-секции показываются условно (`hasDeepAnalysis`, `risks != null`, и т.д.).

   ### Конфигурация (defaults в коде)

   ```
   DeepAnalysis:MinProfitability = 50
   DeepAnalysis:MaxFilesPerTender = 20
   DeepAnalysis:MaxTotalTextChars = 200000
   DeepAnalysis:ReadinessWaitHours = 2
   DeepAnalysis:EnqueueBatchSize = 30
   DeepAnalysis:MaxTenderAgeDays = 30
   DeepAnalysis:DailyBudgetRub = 500
   OpenAI:BaseUrl = https://api.openai.com/v1
   OpenAI:ChatModel = gpt-4o-mini
   OpenAI:FastScoringModel = gpt-4o-mini
   OpenAI:PersonalScoreModel = gpt-4o-mini
   OpenAI:DeepAnalysisModel = gpt-4o-mini
   OpenAI:CustomerSummaryModel = gpt-4o-mini
   OpenAI:CostPerMillionInputRub = 15
   OpenAI:CostPerMillionOutputRub = 60
   UpdateCheck:BatchSize = 100
   UpdateCheck:MaxTenderAgeDays = 30
   UpdateCheck:DelayBetweenRequestsMs = 500
   LotsParse:BatchSize = 30
   ```

   ### Реальные цифры (с продакшна)

   - 02.06.2026: переход с ProxyAPI на прямой OpenAI Platform. Base URL и все модели вынесены в `OpenAI:*` config, поэтому смена модели (`gpt-5.4`, `gpt-5.4-mini`, etc.) делается без правки кода.
   - `CostPerMillion*Rub` — локальная оценка расходов для `DailyTokenUsage`/budget guard. При смене модели обновить эти две ставки под актуальный прайс OpenAI и курс.

   ### Долгосрочный потенциал (Pro+ тариф)

   Когда стабильно 500+ Pro юзеров — можно ввести Pro+ тариф (~1499 руб/мес) с premium-моделью (gpt-4o вместо gpt-4o-mini) для deep analysis. Premium дает: глубже понимание требований, лучше выявление рисков, более качественная рекомендация. Pro же остаётся на mini-модели.

7. **🔬 Доработки после Deep Analysis (этапы 7+)**

   Эти задачи стоят в очереди ПОСЛЕ того как Deep Analysis pipeline (DeepAnalysisJob → данные в TenderScore) полностью отработан на проде. Они дополняют, а не блокируют core-функциональность.

   - [x] **Расширить `tender_screen` на фронте — детальная карточка тендера.** ✅ Сделано 16-20.05.2026. Все deep-секции (Recommendation/Summary/ScoreBreakdown/Risks/Requirements/TechRequirements) + Лоты + документы + ключевые официальные метаданные (финансирование, нацрежим, обеспечения, гарантия) добавлены. **Что ещё впереди:** разделение Free vs Pro (сейчас deep-поля в основном доступны всем), расширение редких шаблонов zakupki и оставшиеся поля вроде критериев оценки/истории изменений/реестрового номера договора.
   - [ ] **AI-фильтрация тендеров с учётом Deep Analysis результатов.** Сейчас в чате GPT может фильтровать по `minProfitability`, `maxCompetition` — но это **быстрый scoring** до глубокого анализа. После раскатки Deep Analysis нужно добавить фильтры: `minOverallScore`, `recommendation in [participate, review]`, `noHighRisks` (отбросить тендеры с risks severity=high category=legal|commercial). Промпт чата надо обновить — пусть GPT знает что эти поля доступны. Также `TenderService.ApplyFilters` — расширить чтобы поддерживал эти поля в SQL. Делать ПОСЛЕ того как Deep Analysis наберёт стабильную выборку (1000+ done) — иначе фильтр будет отсекать почти всё.

8. **🏬 Подключение коммерческих площадок (после MVP, ~3 дня)**

   Параллельно zakupki.gov.ru добавляем B2B-Center, Roseltorg, Сбербанк-АСТ, Газпромбанк-ЭТП. Архитектура к этому готова (см. "Готовность к мульти-источнику" в начале CLAUDE.md). Каждая площадка = свой SearchParser/HtmlParser + Hangfire job. По одному дню на площадку. **Юридический аудит** перед запуском — некоторые ToS запрещают парсинг.

8.5. **🏢 Customer Analytics — досье заказчика с AI-описанием (после MVP, ~2-3 недели)**

   ### Цель и обоснование

   DeepAnalysis сейчас оценивает `customerReliability` и `expectedBidders` на основе **текста ТЗ и названия заказчика** — это догадки. Реальная информация (средний % снижения у заказчика, число уникальных поставщиков, доля расторгнутых контрактов, типичный размер контракта) лежит в **реестре контрактов/договоров zakupki.gov.ru**. Цель фичи — собрать эти данные по каждому заказчику и подкладывать их GPT в DeepAnalysis, чтобы он считал, а не угадывал.

   **Конкурентный контекст:** tenderplan/Контур показывают эти агрегаты пользователю в виде красивых дашбордов с диаграммами. Наше преимущество — **GPT использует эти цифры** для конкретной рекомендации "участвовать/не участвовать", а не показывает их пользователю напрямую. Дашборды мы не повторяем — это лишний UX и работа.

   ### Архитектура: 3 новые сущности

   ```
   CustomerProfile (справочник по ИНН — справочные поля заказчика)
     1:1 CustomerProfileStats (кеш агрегатов + AI-описание)
     1:N Contract (лёгкие записи без тяжёлого контента)
   ```

   **Именование:** `CustomerProfile`, а не `Customer` — последнее уже занято owned-сущностью внутри `Tender` (снимок заказчика с тендера). `CustomerProfile` — единый профиль по ИНН.

   Связь `Tender → CustomerProfile` — **мягкая** через `Tender.Customer.Inn = CustomerProfile.Inn` (owned `Customer` остаётся как есть, не ломаем). `CustomerProfile.Inn` — уникальный индекс. Это позволяет: (а) не переделывать существующий пайплайн тендеров, (б) `Tender` остаётся самодостаточным если по ИНН ничего не нашли.

   ### Pipeline

   ```
   SearchPagesJob → Tender (есть CustomerInn)
        ↓
   UpsertCustomerJob (on-demand) → Customer (карточка организации)
        ↓
   CustomerContractsParseJob (on-demand) → парсит 44-ФЗ + 223-ФЗ реестры → Contract[]
        ↓
   CustomerStatsCalculator → пересчитывает все числовые поля CustomerStats
        ↓
   CustomerAiSummaryJob (по триггеру дельты) → GPT → CustomerStats.AiSummary
        ↓
   DeepAnalysisJob использует CustomerStats в BuildTenderFactsBlock
   ```

   Дополнительно — `CustomerContractsRefreshJob` (recurring, раз в день) обновляет устаревшие заказчики (статусы контрактов меняются: Исполняется → Расторгнут, цена меняется через допсоглашения).

   ---

   ### Блок 1 — Сущности и БД ✅ ВЫПОЛНЕНО (23.05.2026)

   Что сделано:
   - Entities: `CustomerProfile.cs`, `Contract.cs`, `CustomerProfileStats.cs` в `TenderAI.Core/Entities/`
   - Interfaces: `ICustomerProfileRepository`, `IContractRepository`, `ICustomerProfileStatsRepository`
   - Реализации в `TenderAI.Infrastructure/Repositories/`
   - `AppDbContext`: DbSet'ы + OnModelCreating блок с индексами, FK (Cascade) и numeric-типами
   - DI: 3 `AddScoped<>` в `Program.cs`
   - Миграция `20260523112041_AddCustomerAnalytics` (3 таблицы, индексы, FK)

   Поля entities (для справки):

   **`TenderAI.Core/Entities/CustomerProfile.cs`** (новая, не owned):
   ```
   Id (Guid, PK)
   Inn (string, unique index)
   Kpp, Ogrn, Name, ShortName
   Address (string?)
   RegisteredAt (DateTime?)        — дата постановки в ЕИС
   OkveDsJson (string)              — список ОКВЭДов как JSON-массив
   OkpoCode, OkatoCode, OktmoCode  — служебные коды
   ContactEmail, ContactPhone
   IcoCode (string?)                — Идентификационный код заказчика
   ProfileSyncedAt (DateTime)       — когда последний раз дёргали /organization/view
   Contracts44SyncedAt (DateTime?)  — когда последний раз успешно проверяли 44-ФЗ реестр
   Contracts223SyncedAt (DateTime?) — когда последний раз успешно проверяли 223-ФЗ реестр
   ContractsSyncedAt (DateTime?)    — min(Contracts44SyncedAt, Contracts223SyncedAt), null пока один закон не проверен
   CreatedAt
   ```

   **`TenderAI.Core/Entities/Contract.cs`** (новая, **лёгкая** — без ТЗ, документов, длинных описаний):
   ```
   Id (Guid, PK)
   RegistryNumber (string)                 — реестровый номер контракта на zakupki
   LawType (int: 44 / 223)                 — вместе с RegistryNumber образует уникальный ключ
   CustomerInn (FK → Customer.Inn)
   SupplierInn (string?)                    — победитель (может быть null если контракт расторгнут на ранней стадии)
   SupplierName (string?)                   — короткое название для AI-контекста
   InitialPrice (decimal?)                  — НМЦК
   FinalPrice (decimal?)                    — цена контракта (после торгов; обновляется при допсоглашениях)
   SavingsPercent (decimal?)                — computed в коде: (InitialPrice - FinalPrice) / InitialPrice * 100
   OkpdCode (string?)                       — основной ОКПД2
   OkpdName (string?)                       — короткое название категории
   Stage (string)                           — "Исполнение" / "Исполнение прекращено" / "Исполнение завершено" / "Заключение"
   ConcludedAt (DateTime?)                  — дата заключения
   ExecutionStartAt, ExecutionEndAt (DateTime?)
   IsTerminated (bool)                      — расторгнут или нет
   IsSmp (bool)                             — закупка для СМП
   Url (string)
   LastSyncedAt (DateTime)                  — когда последний раз перепроверяли на zakupki
   CreatedAt, UpdatedAt
   ```

   **Что не храним** (намеренно): ТЗ контракта, спецификации, документы (PDF/DOCX/ссылки на них), полные адреса поставки, имена контактных лиц, описание объектов закупки построчно, историю изменений (только финальное состояние).

   **`TenderAI.Core/Entities/CustomerProfileStats.cs`** (1:1 с CustomerProfile, shared PK):
   ```
   CustomerId (PK, FK)
   TotalContracts (int)
   TotalContractsValue (decimal)            — сумма FinalPrice по всем
   ContractsLast12Months (int)
   AvgSavingsPercent (decimal?)             — средний % снижения цены
   AvgParticipantsPerContract (decimal?)    — отложено: для этого нужны протоколы рассмотрения, не на первом этапе
   UniqueSuppliersCount (int)
   ContractsWithoutSavingsPercent (decimal) — доля контрактов где FinalPrice == InitialPrice
   SmpContractsCount (int)
   SmpContractsPercent (decimal)
   TerminatedContractsCount (int)
   TerminatedContractsPercent (decimal)
   AvgContractValue (decimal?)
   TopSuppliersJson (string)                — JSON: топ-5 поставщиков с суммой/количеством для AI-контекста
   TopOkpdJson (string)                     — JSON: топ-5 ОКПД2-категорий
   AiSummary (string?)                      — текст от GPT, 2-3 параграфа
   AiSummaryGeneratedAt (DateTime?)
   AiSummaryBasedOnContractCount (int)      — на скольких контрактах основан текущий AiSummary
   AiSummaryTokensUsed (int)                — для бюджета
   CalculatedAt (DateTime)                  — когда числовые поля пересчитывались
   ```

   **Миграции `AddCustomerAnalytics` + `FixCustomerAnalyticsFoundation`:**
   - Таблицы CustomerProfiles, Contracts, CustomerProfileStats
   - Индексы: CustomerProfile.Inn (unique/alternate key), Contract.(LawType, RegistryNumber) (unique), Contract.(CustomerInn, ConcludedAt) для быстрых агрегатов, Contract.Stage для refresh-job'а
   - Каскад: CustomerProfile → CustomerProfileStats (CASCADE), CustomerProfile → Contract (CASCADE)
   - `CustomerProfile.ProfileSyncedAt`, `CustomerProfile.ContractsSyncedAt`, `Contract.LastSyncedAt`, `CustomerStats.CalculatedAt` — индексы для refresh-логики

   **Интерфейсы и репозитории:**
   - `ICustomerProfileRepository`: `GetByInnAsync`, `GetByInnLightAsync`, `AddAsync`, `UpdateAsync`, `GetStaleActiveInnsAsync(staleDays, activityDays, limit)` — "активный" определяется наличием Tender за последние N дней
   - `IContractRepository`: `GetByRegistryNumberAsync(lawType, registryNumber)`, `GetExistingRegistryNumbersAsync(lawType, set)` (массовый дедуп), `AddRangeAsync`, `UpdateRangeAsync`, `QueryByCustomerInn` (IQueryable для агрегатов), `GetActiveContractsForRefreshAsync` (Stage IN "Исполнение"/"Заключение", LastSyncedAt < threshold)
   - `ICustomerProfileStatsRepository`: `GetAsync(customerProfileId)`, `UpsertAggregatesAsync(stats)`, `UpdateAiSummaryAsync(...)` — числовой пересчёт не стирает `AiSummary`

   ---

   ### Блок 2.0 — Parser Observability Framework ✅ ВЫПОЛНЕНО (23.05.2026)

   Цель: если zakupki.gov.ru поменял HTML или начал отдавать 403/429/пустые страницы, бэк должен быстро дать сигнал, показать причину и сохранить HTML для локального воспроизведения.

   **Что сделано:**
   - Core DTO: `ParseResult<T>`, `ParseIssue`, `ParseFailureCategory`, `ParseIssueSeverity`, `ParserHealthSnapshot`, `ParserFieldHealthStats`, `ParserIssueHealthStats`.
   - Entity: `ParserHealthSample` — persisted окно метрик парсера.
   - `IParserHealthMonitor` + `ParserHealthMonitor` (singleton): in-memory counters per parser, field coverage, issues.
   - `IParserHtmlSnapshotStore` + `FileParserHtmlSnapshotStore`: сохраняет проблемный HTML в `ParserHealth:SnapshotRootPath` (default `/tmp/tenderai-parser-snapshots`), хранит `.html` + `.json` metadata, чистит старые файлы.
   - Jobs:
     - `ParserHealthFlushJob` (`*/5 * * * *`) — сбрасывает in-memory окна в `ParserHealthSamples`.
     - `ParserHealthAlertJob` (`*/5 * * * *`) — email alert через `IEmailSender.SendAsync` на `ParserHealth:AlertEmail`.
     - `ParserSnapshotsCleanupJob` (`0 4 * * *`) — чистит snapshot folders, оставляет последние N на parser.
   - Admin endpoint: `GET /api/admin/parser-health` — JWT + whitelist email (`ParserHealth:AdminEmails`), отдаёт текущие in-memory snapshots и последние samples из БД.
   - Debug endpoints (dev only):
     - `GET /api/_debug/html/parser-snapshots?parser=...`
     - `GET /api/_debug/html/parser-snapshot?parser=...&file=...`
   - Подключено к текущим jobs:
     - `SearchPagesJob`: transport error + no search cards.
     - `HtmlParseJob`: coverage по Region/Customer/Deadline/Contacts, low coverage snapshots, parse exceptions.
   - Миграция `20260523123825_AddParserHealth` создаёт таблицу `ParserHealthSamples`.

   **Категории отказов:**
   - `Transport` — timeout, DNS, 403/429/5xx, невозможно достучаться.
   - `Structural` — HTML есть, но селектор/поле не найдено.
   - `Semantic` — поле найдено, но парсер упал или значение невозможно интерпретировать.

   **Alert thresholds (appsettings):**
   - `TransportFailurePctThreshold`: 30%
   - `StructuralFailurePctThreshold`: 50%
   - `SemanticFailurePctThreshold`: 50%
   - `FieldCoverageDropPctThreshold`: 30 процентных пунктов относительно baseline за 7 дней
   - `AlertCooldownMinutes`: 60, чтобы не спамить почту одной проблемой.

   **Правило для новых парсеров Customer Analytics:** каждый новый parser (`CustomerOrganizationParser`, `Contracts44ListParser`, `Contracts223ListParser`) сразу должен возвращать/репортить `ParseResult<T>` и сохранять snapshot при structural/semantic failures. Старые `GoszakupkiParser`/`GoszakupkiSearchCardParser` мигрируются постепенно; базовая observability уже подключена на уровне jobs.

   ---

   ### Блок 2 — Парсер карточки организации ✅ ВЫПОЛНЕНО (23.05.2026)

   Что сделано:
   - `ExternalServices/Sources/Goszakupki/CustomerOrganizationParser.cs`
     - `BuildSearchUrl(inn)` для `/epz/organization/search/results.html?searchString={INN}`
     - `ExtractOrganizationInfoUrls(searchHtml)` вытаскивает ссылки `/epz/organization/view...info.html?agencyId=...`
     - `ParseInfoPage(html, sourceUrl, expectedInn)` возвращает `ParseResult<CustomerProfile>`
     - Парсит: Inn, Kpp, Ogrn, Name, ShortName, Address, RegisteredAt, Okpo/Okato/Oktmo, ContactEmail, ContactPhone, OkvedsJson, IcoCodesJson
   - `Jobs/UpsertCustomerJob.cs`
     - Проверяет свежесть `CustomerProfile.ProfileSyncedAt` (7 дней) и skip'ает свежие профили
     - По ИНН ищет карточки организации, парсит до 4 ссылок (44/223), merge'ит данные в один `CustomerProfile`
     - Сохраняет `SyncStatus = ok/not_found`
     - При transport/structural/semantic проблемах репортит `ParseResult` в `IParserHealthMonitor` и сохраняет snapshot через `IParserHtmlSnapshotStore`
   - DI:
     - `CustomerOrganizationParser` scoped
     - `AddHttpClient<UpsertCustomerJob>` с UA и timeout 30s
     - `UpsertCustomerJob` scoped
   - Триггеры:
     - `SearchPagesJob` enqueue'ит `UpsertCustomerJob` для новых тендеров, если в карточке уже есть `Customer.Inn`
     - `HtmlParseJob` после `EnrichTender` собирает найденные `Customer.Inn` и enqueue'ит `UpsertCustomerJob`

   **Важно:** отдельной миграции для блока 2 нет — он использует таблицы из Блока 1 (`CustomerProfiles`) и поля `ProfileSyncedAt/ContractsSyncedAt`.

   **`ExternalServices/Sources/Goszakupki/CustomerOrganizationParser.cs`:**
   - Endpoint: `https://zakupki.gov.ru/epz/organization/view44/info.html?agencyId={id}` и `view223/info.html?agencyId={id}`
   - Поиск по ИНН: сначала через `/epz/organization/search/results.html?searchString={INN}` — получаем agencyId, дальше переход на карточку
   - Альтернатива: если поиск по ИНН возвращает несколько записей (44 и 223 раздельно) — собираем оба agencyId и парсим обе карточки
   - Извлечение: Name, Kpp, Ogrn, ОКПО/ОКАТО/ОКТМО, ОКВЭДы (массив), Address, ContactEmail, ContactPhone, IcoCode, дата постановки в ЕИС
   - Хелперы — переиспользуем `ParseDate`, `RegionMap.GetCode()` из существующего `GoszakupkiParser`
   - **Тонкость:** один и тот же ИНН может быть зарегистрирован как заказчик и по 44, и по 223 раздельно (разные agencyId, разные ИКУ). Объединяем в одного Customer по ИНН, ИКУ — массив (новое поле `IcoCodes` JSON если важно).

   **`Jobs/UpsertCustomerJob.cs`:**
   - Триггер: `SearchPagesJob` сохраняет новый Tender → `BackgroundJob.Enqueue<UpsertCustomerJob>(j => j.Run(inn))`
   - Дедуп: если `CustomerProfile.ProfileSyncedAt > now - 7 days` → skip
   - HTTP через `AddHttpClient<UpsertCustomerJob>` с UA, timeout 30s
   - Сохраняет/обновляет Customer
   - После успеха — enqueue `CustomerContractsParseJob(inn)` (если `CustomerStats.CalculatedAt` отсутствует или старее 30 дней)

   ---

   ### Блок 3.1 — Парсеры списка контрактов (44 + 223) ✅ ВЫПОЛНЕНО (23.05.2026)

   Что сделано:
   - Поле `Contract.SourceInternalId (string?, maxLen 64)` — нужен для 223-ФЗ ID детальной страницы (`/card/contract-info.html?id=N`). У 44-ФЗ остаётся null.
   - Миграция `20260523xxxxxx_AddContractSourceInternalId` (одна колонка).
   - `ExternalServices/Sources/Goszakupki/Contracts44ListParser.cs` — список 44-ФЗ.
   - `ExternalServices/Sources/Goszakupki/Contracts223ListParser.cs` — список 223-ФЗ.
   - `Jobs/CustomerContractsParseJob.cs` — on-demand, принимает `(inn, lawType)`. `[AutomaticRetry(Attempts=1)]`, `[DisableConcurrentExecution]`.
   - DI: `AddScoped<Contracts44ListParser>`, `AddScoped<Contracts223ListParser>`, `AddHttpClient<CustomerContractsParseJob>` (UA + 30s timeout), `AddScoped<CustomerContractsParseJob>`.
   - Триггер: `UpsertCustomerJob.Run` после успешного апсерта профиля enqueue'ит `CustomerContractsParseJob(inn, 44)` + `CustomerContractsParseJob(inn, 223)`.
   - Fixtures: `TenderAI.ParserTests/Fixtures/contracts/contracts{44,223}_*.html` × 4 (MosZhilNII + Tretyakov для 44, Arctic + RZD для 223).
   - 6 новых fixture-тестов в `TenderAI.ParserTests/Program.cs`. Всего 14/14 pass.

   **Ключевой URL-параметр:** `customerInn=NNN` (БЕЗ `searchString=`). zakupki ищет контракты по ИНН заказчика только так; `searchString` ищет по тексту/регномеру и для ИНН **не работает** (даёт 0 результатов).

   **Что парсер списка извлекает из карточки:**
   `RegistryNumber, Stage, FinalPrice, ConcludedAt, ExecutionEndAt, Url, IsTerminated (computed из Stage), SourceInternalId (только 223)`.

   **Что в карточке списка НЕТ** (берётся в Блоке 3.2 с детальных страниц):
   `SupplierInn, SupplierName, InitialPrice (НМЦК — из родительского Tender по regNumber), OkpdCode, IsSmp`.

   **Pagination job:**
   - `MaxPagesPerLaw = 10` × `RecordsPerPage = 50` → до 500 контрактов на закон.
   - `MaxContractAgeYears = 3` — карточки с `ConcludedAt < now - 3y` отфильтровываются после парсинга страницы.
   - `DelayBetweenRequestsMs = 2000` между страницами.
   - **Incremental stop:** если на странице все RegistryNumber уже в БД (через `GetExistingRegistryNumbersAsync(lawType, set)`) — пагинация прекращается.

   **`ContractsSyncedAt` НЕ обновляется** в этой job — будет общий координатор в Блоке 5, когда оба закона пройдут.

   ---

   ### Блок 3.2 — Парсеры деталей контракта ✅ ВЫПОЛНЕНО (24.05.2026)

   Что сделано:
   - Поля `Contract.DetailsParsedAt (DateTime?)` (флаг "пробовали обогатить детали", индекс для job-выборки) и `Contract.TenderRegNumber (string?)` (реестр номер тендера-родителя).
   - Миграция `20260524xxxxxx_AddContractDetailsAndTenderRefs` (2 колонки + индекс на DetailsParsedAt).
   - `Contract44DetailParser.cs`: методы `ParseCommonInfo` (SupplierInn, SupplierName, TenderRegNumber, ProcurementMethod, ExecutionStart/End, IsSmp) и `ParsePaymentInfo` (OkpdCode, OkpdName из ссылки на `/epz/ktru/ktruCard/commonInfo.html?itemId=`).
   - `Contract223DetailParser.cs`: методы `ParseContractInfo` (TenderRegNumber, ProcurementMethod, даты, IsSmp; **lenient** — Success=true даже при пустом SupplierInn, это норма для 223) и `ParseContractSubject` (OkpdCode из таблицы предмета договора).
   - `ContractDetailParseJob.cs` recurring `*/10 минут`:
     - Take(BatchSize=30) контрактов с `DetailsParsedAt == null`.
     - Per contract: 2 HTTP-запроса (common-info/payment-info для 44; contract-info/contract-subject для 223), delay 2с между ними.
     - **Look-up InitialPrice**: сначала `Tenders.Where(ExternalId == TenderRegNumber).Select(StartPrice)`; если miss — backup `extendedsearch/results.html?searchString={regNumber}` через **уже существующий** `GoszakupkiSearchCardParser`.
     - Computed `SavingsPercent = (Initial - Final) / Initial * 100` (round 2).
     - `DetailsParsedAt = now` ВСЕМ обработанным (даже если ничего не извлекли — иначе зацикливаемся).
     - `[DisableConcurrentExecution(1800s)]`, `[AutomaticRetry(Attempts = 1)]`.
   - DI в `Program.cs`: 2 scoped parser'а + `AddHttpClient<ContractDetailParseJob>` (UA + 30s timeout) + scoped job + recurring `contract-detail-parse` (`*/10 * * * *`).
   - Конфиг `ContractDetail:BatchSize=30`, `DelayBetweenRequestsMs=2000` в `appsettings.json`.
   - 4 новых fixture-теста в `TenderAI.ParserTests/Program.cs`. Итого 18/18 pass.

   **Архитектурный нюанс — InitialPrice без HTTP:**
   На страницах контракта (ни 44, ни 223) НМЦК **отсутствует**. Берём из `Tenders.ContractPrice.StartPrice` по `ExternalId == TenderRegNumber`. Если родительский Tender не в нашей БД (типичный случай — контракт 2024 года, мы фильтруем `PublishedAt > now-2d`) → дёргаем `extendedsearch?searchString={regNumber}` (1 HTTP) и парсим карточку через `GoszakupkiSearchCardParser` (переиспользуем). Полученный `StartPrice` записывается в `Contract.InitialPrice` — следующих HTTP не будет, результат закэширован в строке Contract.

   **Расход HTTP на батч 30 контрактов:** worst case (все 44, ни одного родительского Tender в БД) — 30 × 3 = 90 запросов × 2с = ~3 минуты на батч. На 100 батчей/сутки → 5 часов работы job'а. С учётом `*/10 минут` запуска (144 раза/сутки) — за 24 часа обработаем ~4300 контрактов, чего более чем достаточно для on-demand нагрузки.

   ---

   ### Блок 3.3 (зарезервировано — на случай дополнительных детальных полей)

   Цель оригинальная: дополнить лёгкие Contract'ы из Блока 3.1 недостающими полями (SupplierInn, OkpdCode, InitialPrice через родительский Tender) → дать возможность вычислить `SavingsPercent`.

   **Парсеры детальной страницы:**
   - `Contract44DetailParser` — парсит `/epz/contract/contractCard/common-info.html?reestrNumber={RegistryNumber}` (общая инфо, поставщик, обеспечение) + `/payment-info-and-target-of-order.html?reestrNumber={RegistryNumber}` (ОКПД2 в объектах закупки).
   - `Contract223DetailParser` — парсит `/epz/contractfz223/card/contract-info.html?id={SourceInternalId}` + `/contract-subject.html?id={SourceInternalId}` (ОКПД2 в объектах закупки).
   - Селекторы 44 совпадают с `GoszakupkiParser.EnrichFrom44` (`section__title`/`section__info`/`blockInfo__*`) — можно переиспользовать helpers.
   - Селекторы 223 — смесь `section__title/section__info` + `common-text__title-inn`/`common-text__value` + `rightBlock__price`.

   **Что парсер деталки извлекает:**
   - 44: `SupplierInn`, `SupplierName`, `OkpdCode`, `IsSmp` (если виден в обеспечении/способе закупки), точные `ExecutionStartAt`/`ExecutionEndAt`, `TenderRegNumber` (из ссылки на извещение).
   - 223: `OkpdCode`, точные даты, `TenderRegNumber` (опц.). `SupplierInn` **часто null** — 223-ФЗ закон не обязывает раскрывать поставщика.

   **InitialPrice (НМЦК) — БЕЗ дополнительного HTTP-запроса:**
   На странице контракта **НМЦК отсутствует** (ни в 44, ни в 223). Берётся из родительского `Tender.ContractPrice.StartPrice` look-up по `Tenders.ExternalId == TenderRegNumber`. Если тендер не в нашей БД — `InitialPrice = null`, `SavingsPercent = null`. Это нормально: мы не парсим все тендеры РФ.

   **`SavingsPercent` computed:** `(InitialPrice - FinalPrice) / InitialPrice * 100` в `ContractDetailParseJob` если оба значения известны.

   **`ContractDetailParseJob`:**
   - Recurring `*/10 минут` — берёт Contract'ы с `SupplierInn == null AND OkpdCode == null` (т.е. ещё не обогащённые).
   - Take(30) за тик, `DelayBetweenRequestsMs = 2000`.
   - `[DisableConcurrentExecution]`, `[AutomaticRetry(Attempts = 1)]`.

   ---

   ### Блок 4 — (зарезервировано — может быть объединён с 3.2 или отдельные парсеры подзакупочной аналитики)

   ---

   ### Блок 5 — Hangfire jobs ✅ ВЫПОЛНЕНО (24.05.2026)

   **`CustomerContractsParseJob.cs`** (on-demand):
   - Параметры: `Run(string inn, int lawType)` — отдельные job'ы для 44-ФЗ и 223-ФЗ, чтобы сбой одного закона не блокировал второй.
   - Pagination до условий выхода (см. Блок 3)
   - **Дедуп по `(LawType, RegistryNumber)`:** существующие записи обновляем (Stage, FinalPrice, ExecutionEndAt, IsTerminated, LastSyncedAt) — статусы и цены могут меняться
   - После каждого успешного прохода → enqueue `CustomerStatsRecalcJob(customerInn)` даже при 0 контрактах, чтобы создать `CustomerProfileStats` с `TotalContracts=0`.
   - **После успешного завершения** двигает `CustomerProfile.Contracts44SyncedAt` или `Contracts223SyncedAt`. Общий `ContractsSyncedAt = min(44, 223)` выставляется только когда оба закона успешно проверены. На transport/structural-ошибке отметка соответствующего закона остаётся старой — координатор подхватит снова.
   - `[DisableConcurrentExecution(timeoutInSeconds: 1800)]`, `[AutomaticRetry(Attempts = 1)]`
   - DelayBetweenRequestsMs = 2000 между HTTP-запросами

   **`CustomerContractsRefreshJob.cs`** (recurring, `0 3 * * *` — раз в сутки в 3 ночи):
   - Выбирает активных заказчиков через `ICustomerProfileRepository.GetStaleActiveInnsAsync(staleDays, activityDays, limit)`.
   - Stale = `Contracts44SyncedAt == null` или `Contracts223SyncedAt == null`, либо общий `ContractsSyncedAt == null`/старее `Customer:ContractsRefreshDays` (default 7).
   - Активный = заказчик, по которому видели тендеры за `Customer:ContractsRefreshActivityDays` (default 30).
   - Берёт батч `Customer:ContractsRefreshBatchSize` (default 50).
   - На каждый ИНН enqueue'ит две задачи: `CustomerContractsParseJob(inn, 44)` и `(inn, 223)`.
   - **`ContractsSyncedAt` НЕ обновляется** в координаторе — это делает сам `CustomerContractsParseJob` после успешного завершения. Если Parse упал (бан/сеть) — отметка остаётся старой, следующий тик координатора подхватит снова.
   - DI: `AddScoped<CustomerContractsRefreshJob>()`, recurring id `customer-contracts-refresh`.

   **`CustomerStatsRecalcJob.cs`** (триггерится после ContractsParseJob):
   - Чисто SQL/LINQ агрегация — без HTTP, без LLM
   - Использует `CustomerStatsCalculator` (см. Блок 6)
   - После пересчёта проверяет триггер AiSummary (см. Блок 7) — если сработал, enqueue `CustomerAiSummaryJob`

   ---

   ### Блок 6 — Расчёт статистики ✅ ВЫПОЛНЕНО (24.05.2026)

   Что сделано:
   - `Services/CustomerStatsCalculator.cs` (static, чистая функция):
     ```csharp
     public static CustomerProfileStats Calculate(
         Guid customerProfileId,
         IReadOnlyList<Contract> contracts,
         DateTime nowUtc);
     ```
   - **Архитектурное решение:** работает с **уже материализованным** списком (не IQueryable). Job делает `ToListAsync()` сам и передаёт. Плюсы: тривиально юнит-тестируется (`new List<Contract>` → `Calculate` → assert), нет зависимости от EF Core. При сотнях-тысячах контрактов на заказчика in-memory агрегация — миллисекунды. При 100k+ контрактов на одного — переедем на SQL aggregates (пока не актуально).
   - Все агрегаты считаются **в одном проходе** по списку: TotalContracts, TotalContractsValue, ContractsLast12Months, AvgSavingsPercent (только по non-null), UniqueSuppliersCount (HashSet), ContractsWithoutSavingsPercent (SavingsPercent == 0), SmpCount/Percent, TerminatedCount/Percent, AvgContractValue.
   - **TopSuppliersJson:** `GroupBy(SupplierInn).OrderByDescending(Sum(FinalPrice)).Take(5)` → JSON `[{inn, name, count, totalValue}, ...]`. SupplierName берётся первый встретившийся не-null (между recalc'ами может прыгать, не критично).
   - **TopOkpdJson:** `GroupBy(OkpdCode).OrderByDescending(Count).Take(5)` — по числу контрактов (характеризует "что заказчик покупает чаще"), не по сумме.
   - **Защита от деления на ноль:** если `TotalContracts == 0` — возвращаем skeleton с нулями и пустыми JSON.
   - **AI-поля не трогаются:** через `ICustomerProfileStatsRepository.UpsertAggregatesAsync` (уже разделён в Блоке 1). AiSummary/ReliabilityScore/RedFlagsJson обновляются отдельно в Блоке 7.
   - **StatsCompletedAt:** `CustomerStatsRecalcJob` выставляет timestamp только когда у заказчика успешно проверены оба реестра (`Contracts44SyncedAt != null` и `Contracts223SyncedAt != null`) и у всех найденных контрактов есть `DetailsParsedAt`. Пока null — статистика промежуточная, AI-summary и DeepAnalysis её не считают финальным baseline.

   **`Jobs/CustomerStatsRecalcJob.cs`** (on-demand):
   - `Run(string customerInn)`, `[DisableConcurrentExecution(60s)]`, `[AutomaticRetry(Attempts = 1)]`.
   - Алгоритм: `GetByInnLightAsync` → `QueryByCustomerInn.ToListAsync()` → `Calculate` → `UpsertAggregatesAsync`. Без HTTP, без LLM.
   - AI-summary enqueue происходит только если `StatsCompletedAt != null`, чтобы GPT-портрет заказчика не генерировался по неполной статистике.
   - Логирует TotalContracts/AvgSavingsPercent/UniqueSuppliersCount для observability.

   **Триггеры (простой подход без debounce):**
   - `CustomerContractsParseJob.Run` — в конце каждого успешного прохода: `BackgroundJob.Enqueue<CustomerStatsRecalcJob>(j => j.Run(customerInn))`.
   - `ContractDetailParseJob.Run` — после батча, по каждому уникальному `CustomerInn` среди обработанных контрактов.
   - Дедуп Hangfire не делает — на шторме обновлений могут наслаиваться recalc'ы, но они idempotent и копеечные (~мс), так что OK. Дебаунс введём если в проде увидим перегруз.

   **Тесты:** 6 unit-тестов на `CustomerStatsCalculator` с синтетическими `List<Contract>` (без EF). Покрывают: empty, single-full, mix SMP+terminated, missing-savings (avg only by non-null), top-suppliers ordering, mix 44+223 в одном агрегате.

   ### Блок 6 (старый набросок — оставлен для истории)

   **Триггер пересчёта AiSummary (после `CustomerStatsRecalcJob`):**
   ```csharp
   bool ShouldRegenerateAiSummary(CustomerStats stats)
   {
       int delta = stats.TotalContracts - stats.AiSummaryBasedOnContractCount;
       int threshold = Math.Max(
           Config.AiSummaryDeltaMinAbsolute,            // 20
           stats.TotalContracts / Config.AiSummaryDeltaPercentageInverse); // /20 = 5%
       
       // Аномалия: % снижения изменился на 5+ п.п. от прошлой генерации
       bool anomaly = Math.Abs(stats.AvgSavingsPercent - prevAvgSavings) >= 5m;
       
       return delta >= threshold || anomaly;
   }
   ```
   На любом размере базы стоимость одного заказчика — копейки в год (см. таблицу в обсуждении выше; вкратце: при 10 контрактах — никогда не пересчитываем чаще чем через 20, при 10k — каждые 500).

   ---

   ### Блок 7 — AI-описание (AiSummary) ✅ ВЫПОЛНЕНО (24.05.2026)

   Что сделано:
   - `DTOs/CustomerAiSummaryResult.cs` — результат GPT: `Summary`, `ReliabilityScore`, `RedFlags`, `TokensIn`, `TokensOut`, `TokensUsed`.
   - `CustomerAiSummaryGptService.GenerateCustomerAiSummary(profile, stats, recentContracts)`:
    - использует тот же `OpenAIClient`, `OpenAI:CustomerSummaryModel` (fallback `OpenAI:ChatModel`) и общий `GptRuntime.SemaphoreSlim(20)`;
     - `ResponseFormat = JsonObject`, `Temperature = 0.4`;
     - user-message содержит компактный JSON: профиль заказчика, агрегаты `CustomerProfileStats`, top suppliers/top okpd, sample последних контрактов (по умолчанию 10);
     - system prompt требует русский JSON без markdown: `{summary, reliabilityScore, redFlags}`;
     - `ReliabilityScore` clamp'ится в диапазон 0..100, usage-токены возвращаются в DTO.
   - `Services/CustomerAiSummaryService.cs`:
     - thin wrapper над `CustomerAiSummaryGptService.GenerateCustomerAiSummary`;
     - `ShouldRegenerate(...)` — чистая функция для delta/anomaly-триггера (min contracts, absolute delta, percentage delta, изменение AvgSavingsPercent на N п.п.).
   - `Jobs/CustomerAiSummaryJob.cs`:
     - `Run(Guid customerProfileId)`, `[DisableConcurrentExecution(300s)]`, `[AutomaticRetry(Attempts = 1)]`;
     - загружает `CustomerProfile + Stats`, проверяет минимум контрактов (`Customer:AiSummaryMinContracts`, default 5);
     - budget guard: если текущая стоимость `DailyTokenUsage` достигла `Customer:AiSummaryBudgetGuardPct` от дневного бюджета (default 80%) — skip без exception;
     - берёт sample последних контрактов (`Customer:AiSummaryRecentSampleSize`, default 10);
     - сохраняет только AI-поля через `ICustomerProfileStatsRepository.UpdateAiSummaryAsync(...)`: `AiSummary`, `ReliabilityScore`, `RedFlagsJson`, `AiSummaryGeneratedAt`, `AiSummaryBasedOnContractCount`, `AiSummaryTokensUsed`;
     - учитывает токены через `ITokenUsageTracker.RecordUsageAsync(...)`.
   - `CustomerStatsRecalcJob` после `UpsertAggregatesAsync` сравнивает свежую статистику с предыдущей и enqueue'ит `CustomerAiSummaryJob`, если сработал delta/anomaly-trigger.
   - DI: `AddScoped<CustomerAiSummaryService>()`, `AddScoped<CustomerAiSummaryJob>()`.
   - Тесты: unit-тесты на `CustomerAiSummaryService.ShouldRegenerate` (below-min skip, missing previous summary, small delta skip, incomplete→complete stats, large delta, savings anomaly).

   Важно: это **on-demand** AI pipeline, не recurring. Генерация идёт только после пересчёта статистики и только когда данные реально изменились достаточно сильно.

   ---

   ### Блок 8 — Интеграция в DeepAnalysis ✅ ВЫПОЛНЕНО (24.05.2026)

   **`TenderAnalysisGptService.DeepAnalyze` / `BuildTenderFactsBlock`:**
   - `DeepAnalyze(Tender, documentsText, CustomerProfileStats? customerStats = null)` принимает статистику заказчика как optional контекст.
   - `BuildTenderFactsBlock` теперь дополняет официальные метаданные блоком "**ИСТОРИЯ ЗАКАЗЧИКА**":
   ```
   ИСТОРИЯ ЗАКАЗЧИКА (анализ за последние 3 года):
   - Всего контрактов: 1835 на 75 млрд ₽
   - Средний % снижения цены: 15.3%
   - Уникальных поставщиков: 820
   - Контрактов без снижения: 17% (низкая конкуренция)
   - Доля СМП-контрактов: 34%
   - Расторгнутых контрактов: 0.2%
   
   КРАСНЫЕ ФЛАГИ:
   - [из CustomerStats.RedFlags]
   
   КРАТКИЙ ПОРТРЕТ ЗАКАЗЧИКА:
   [CustomerStats.AiSummary]
   ```
   - Если статистики ещё нет, `StatsCompletedAt = null`, или у контрактов этого заказчика есть `DetailsParsedAt = null` — DeepAnalysis не стартует для тендеров с валидным `Customer.Inn`: `DeepStatus = waiting_customer_stats`, затем `DeepAnalysisEnqueueJob` подхватывает повторно.
   - Если статистика собрана, но контрактов 0 — это не штраф: блок явно пишет `unknown/neutral`, а `customerReliability` фиксируется на нейтральных `50/100`.
   - В prompt DeepAnalyze добавлены правила: история заказчика — точные агрегаты, `ReliabilityScore` является главным источником для `customerReliability`, red flags добавлять в risks только если они значимы для подрядчика.

   **Изменения в DeepAnalyzeAggregator:**
   - `DeepAnalysisAggregator.ApplyCustomerStats(dto, customerStats)` детерминированно заменяет компонент `profitability.components.customerReliability` на `CustomerStats.ReliabilityScore`, если он есть.
   - Если `CustomerStats.TotalContracts = 0` и `ReliabilityScore` ещё нет — компонент заменяется на нейтральные `50/100`, чтобы новый/не найденный заказчик не получал автоматический ноль.
   - После этого `FillAggregates` считает `profitability.total`, `competition.total`, `overallScore`, `recommendation` по старой формуле, но вход `customerReliability` теперь точнее.
   - `competition.expectedBidders` получает исторический сигнал через prompt (доля контрактов без снижения, unique suppliers, avg participants если появится), но не override'ится в коде, чтобы не затереть специфику текущего ОКПД/ТЗ.

   **`DeepAnalysisJob`:**
   - До скачивания документов ждёт `CustomerProfileStats.StatsCompletedAt`, завершение detail enrichment (`Contracts.DetailsParsedAt != null`) и проверяет, что `StatsCompletedAt` не старее последнего изменения контрактов. Это экономит S3/GPT и гарантирует, что DeepAnalysis не уйдёт без customer baseline.
   - Перед GPT-вызовом загружает `CustomerProfileStats` по `Tender.Customer.Inn`.
   - Передаёт stats в `TenderAnalysisGptService.DeepAnalyze(tender, documentsText, customerStats)`.
   - Fingerprint cache теперь учитывает заказчика: cached deep-analysis берётся только для того же ИНН, иначе можно перетащить чужой `customerReliability`.
   - Если `CustomerStats.AiSummaryGeneratedAt` свежее старого cached deep-analysis — cache не используется, чтобы новый customer history context попал в prompt.

   **Тесты:** unit-тесты на `DeepAnalysisAggregator.ApplyCustomerStats`: reliabilityScore заменяет GPT-компонент и меняет profitability total; `TotalContracts=0` даёт нейтральные 50; при null stats старый компонент сохраняется. Общий parser/unit раннер: 36/36 pass.

   ---

   ### Блок 9 — Конфигурация

   В `appsettings.json` (defaults в коде):
   ```
   Customer:OrganizationRefreshDays = 7
   Customer:ContractsRefreshDays = 7
   Customer:ContractsRefreshActivityDays = 30
   Customer:ContractsRefreshBatchSize = 50
   Customer:MaxPagesPerLaw = 10
   Customer:MaxContractAgeYears = 3
   Customer:DelayBetweenRequestsMs = 2000
   Customer:HttpTimeoutSeconds = 30
   Customer:AiSummaryMinContracts = 5
   Customer:AiSummaryDeltaMinAbsolute = 20
   Customer:AiSummaryDeltaPercentageInverse = 20  (= 5%)
   Customer:AiSummaryAnomalyThreshold = 5         (п.п. для AvgSavingsPercent)
   Customer:AiSummaryRecentSampleSize = 10
   Customer:AiSummaryBudgetGuardPct = 80
   ```

   ---

   ### Блок 10 — Edge cases и устойчивость

   - **Капча/бан по IP:** ловим HTTP 403/429 → exponential backoff, ретрай через Hangfire. После 5 неудач помечаем `CustomerStats.SyncStatus = "blocked"`, ждём сутки.
   - **Несуществующий ИНН** (опечатка в карточке тендера): парсер карточки организации возвращает 0 результатов → `Customer.SyncStatus = "not_found"`, повторно не дёргаем.
   - **Пустой реестр контрактов:** новый заказчик, ещё нет контрактов → `CustomerStats.TotalContracts = 0`, AiSummary не генерируется. В DeepAnalysis блок "История заказчика" заменяется на "Новый заказчик, истории нет".
   - **Заказчик с 1-2 контрактами:** статистика недостоверна. Минимум 5 контрактов для генерации AiSummary, иначе пишем дефолтный "Недостаточно данных для анализа".
   - **Разница 44 vs 223 у одного ИНН:** объединяем контракты в общий пул для агрегатов, но в TopOkpdJson разделяем по LawType (44 и 223 разные классификации).
   - **Допсоглашения 44-ФЗ меняют цену:** `CustomerContractsRefreshJob` ловит изменения `FinalPrice` при следующем sync — пересчитываем агрегаты.
   - **Расторжение:** Stage меняется на "Исполнение прекращено" → `IsTerminated = true` → попадает в TerminatedContractsCount при следующем пересчёте.

   ---

   ### Блок 11 — Тесты (fixture-driven)

   Под существующий паттерн `TenderAI.ParserTests/`:
   - `CustomerOrganizationParser` — fixture HTML карточки организации (44-ФЗ и 223-ФЗ)
   - `Contracts44ListParser` — fixture HTML страницы поиска контрактов 44-ФЗ
   - `Contracts223ListParser` — fixture HTML страницы поиска договоров 223-ФЗ
   - `CustomerStatsCalculator` — unit tests на синтетических Contract[] (пустой, 1 контракт, 100 контрактов, мульти-поставщик)
   - `ShouldRegenerateAiSummary` — таблица сценариев (delta меньше порога / больше / аномалия / без аномалии)

   Запуск как сейчас: `dotnet run --project TenderAI.ParserTests/`.

   **Fixture harvester (TODO после Customer Analytics v2 MVP):**
   - Создать структуру `TenderAI.ParserTests/Fixtures/` по доменам:
     - `tenders/` — карточки извещений/тендеров;
     - `contracts/` — контракты 44-ФЗ;
     - `agreements/` — договоры 223-ФЗ;
     - `plan-orders/` — план-графики/план-заказы;
     - `customers/` — карточки заказчиков.
   - Добавить dev-only utility/job, который скачивает по 10-15 разных HTML-страниц
     каждого типа и раскладывает их по папкам.
   - Имена файлов должны быть человекочитаемыми и стабильными:
     `{kind}_{law}_{registryOrInn}_{slugified-title}.html`, например
     `tender_44_0373200642726001000012_remont-zdaniya.html`.
   - Сразу сохранять рядом metadata `.json`: исходный URL, дата скачивания, закон,
     registry number / ИНН, title/name. Это даст воспроизводимые parser-tests без
     ручного копирования страниц из браузера.

   ---

   ### Блок 12 — Customer Analytics API + фронт ✅ ВЫПОЛНЕНО (24.05.2026)

   **Backend:**
   - `DTOs/CustomerAnalyticsDTO.cs` — API-модель для экрана заказчика:
     - `profile`: Name/ShortName/Inn/Kpp/Ogrn/Address/Okveds/contacts/sync timestamps;
     - `stats`: числовые агрегаты, `AiSummary`, `ReliabilityScore`, `RedFlags`, `TopSuppliers`, `TopOkpd`;
     - `statsLocked`: true для Free-пользователя.
   - `CustomerController.cs`: `GET /api/customers/{inn}`.
     - Нормализует ИНН.
     - `404 customer_not_found`, если профиля ещё нет.
     - Free получает базовый профиль и `stats=null, statsLocked=true`.
     - Pro получает полный `CustomerProfileStats`.
     - Сырые JSON-поля `TopSuppliersJson`, `TopOkpdJson`, `RedFlagsJson` распаковываются в массивы DTO.

   **Flutter:**
   - `core/models/customer_analytics.dart` — модели `CustomerAnalytics`, `CustomerProfile`, `CustomerProfileStats`, `CustomerTopSupplier`, `CustomerTopOkpd`.
   - `core/services/customer_service.dart` — `GET /api/customers/{inn}`.
   - `features/customers/customer_screen.dart`:
     - header: название/ИНН/КПП/адрес/ОКВЭДы;
     - блок "Анализ заказчика" с `AiSummary`, `ReliabilityScore`, red flags;
     - grid 2x3 ключевых метрик;
     - списки топ-поставщиков и топ-ОКПД;
     - Free/пока-пустая статистика показывает compact locked/pending card.
   - `TenderScreen`: карточка заказчика стала кликабельной и ведёт в `CustomerScreen`, если есть ИНН.

   **Проверки:** backend build OK, Flutter analyze по новым файлам + `tender_screen.dart` OK, parser/unit runner 31/31 pass.

   ---

   ### Блок 13 — Free/Pro разделение ✅ ВЫПОЛНЕНО (бэкенд, 24.05.2026)

   **Что сделано на бэке (всё через `PlanLimits.HasActivePro(user)`):**
   - Чат: Free = 5 сообщений/день (`PlanLimits.FreeDailyChatLimit` + `User.DailyChatCount` + `ChatCountResetAt`). `GptController` 429 при превышении.
   - PersonalTenderScore: только Pro. Free получает `tender.Scores = null` (см. `TenderService`).
   - `GET /api/tenders/TendersFeed` и `GET /api/tenders/{id}`: Free получает `TenderScore` со срезанными deep-полями через `TenderController.StripDeepAnalysis` (OverallScore/ScoreBreakdown/Summary/TechnicalRequirements/Risks/RequirementsForBidder/Recommendation/Confidence/DeepStatus/Fingerprint/Tokens обнулены). Остаются: Profitability, Competition, Description.
   - `POST /api/tenders/{id}/request-reanalysis`: Pro-only (403 `pro_only`) + rate-limit 5/день.
   - `GET /api/customers/{inn}` (`CustomerController`): Free получает `profile` + `stats=null, statsLocked=true`. Pro — полный `CustomerProfileStats` через `CustomerAnalyticsDTO`.
   - Профили поиска: лимит `PlanLimits.FreeSearchProfileLimit = 1`, `ProSearchProfileLimit = 10` — `SearchProfileService.CreateProfile` кидает `SearchProfileLimitException`, `SearchController` отдаёт 403 `profile_limit`.
   - **Регионы:** `PlanLimits.FreeRegionCodesLimit = 1`. `SearchProfileService.UpdateProfile` десериализует `ParsedSearchParams` и кидает `RegionCodesLimitException` если Free пытается сохранить ≥2 региона. `SearchController.UpdateProfile` возвращает 403 `region_limit`.
   - Уведомления: PRO-only — `SearchProfileService.UpdateProfile` форсирует `NotificationsEnabled = false` для Free даже если DTO пришёл `true`.

   **Что НЕ делаем на бэке:**
   - **Атрибут `[ProOnly]`** — overhead не оправдан, `PlanLimits.HasActivePro` inline-проверка достаточна (используется в 5 эндпоинтах).
   - **Разделять DeepAnalysis prompt для Free vs Pro** — DeepAnalysis генерируется один раз batch'ом (`DeepAnalysisJob`), не per-user. `CustomerProfileStats` всегда попадает в prompt; Free просто не видит результирующие deep-поля через `StripDeepAnalysis` на API-возврате. Это правильный split: один анализ — два режима выдачи.

   **Что осталось на Flutter (отдельный заход):**
   - Paywall-плашки в местах где Free упирается в лимит (создание 2-го профиля, выбор 2-го региона, deep-секции тендера, locked CustomerScreen).
   - CTA «Оформить Pro» с переходом на paywall-экран (UI зависит от того что выберем — ЮKassa веб или App Store IAP).

   ---

   ### Блок 14 — Последовательность работы

   Реализуем строго по порядку, каждый блок проверяем на проде до перехода к следующему:

   1. **Неделя 1: Блок 1 (сущности+миграция) + Блок 2 (парсер карточки) + UpsertCustomerJob.** В конце недели — все новые тендеры обогащают Customer базу. Контракты ещё не парсятся.
   2. **Неделя 2: Блок 3 + Блок 4 (парсеры контрактов 44 и 223) + Блок 5 (jobs).** В конце недели — Contract таблица наполняется, видим реальные данные.
   3. **Неделя 3: Блок 6 (CustomerStatsCalculator) + Блок 7 (CustomerAiSummary) + Блок 8 (интеграция в DeepAnalysis).** В конце — GPT в DeepAnalysis получает историю заказчика, видим качественное улучшение скоринга.
   4. **Параллельно блокам 1-3:** Блок 10 (edge cases) и Блок 11 (тесты).
   5. **Отдельный заход после бэка:** Блок 12 (фронт) — ~1 неделя.
   6. **Финальный заход:** Блок 13 (Free/Pro разделение) — ~1 день после фронта.

   **Общая оценка:** 3 недели бэка + 1 неделя фронта + полировка. Не пытаться сделать всё за раз — каждая неделя должна заканчиваться рабочим состоянием на проде.

   ---

   ### Зависимости и риски

   - **Risk:** zakupki может ввести капчу / rate-limiting на поиск контрактов (статья CNews от 10.01.2025). Mitigation: низкий темп (2 сек между запросами), on-demand парсинг (не качаем "всю РФ"), готовность переехать на SOAP API ЕИС с КЭП в крайнем случае.
   - **Risk:** AI описание может галлюцинировать ("у заказчика проблемы с поставщиками" без оснований). Mitigation: явно требуем `redFlags[]` со ссылкой на конкретные цифры; в системном промпте — "если данных мало или они противоречивы, прямо скажи об этом".
   - **Risk:** При большом потоке новых заказчиков (>1000/день) GPT-бюджет на AiSummary может вырасти. Mitigation: budget guard + порог в 5+ контрактов до первой генерации.
   - **Risk:** Расхождение между HTML-парсером и реальной структурой страницы поиска контрактов после рефакторинга zakupki. Mitigation: fixture-тесты + monitoring на `Contract.LastSyncedAt` — если массовый рост `SyncStatus = "failed"`, алерт.
   - **Зависимость:** Этот блок имеет смысл **только после** того как DeepAnalysis работает стабильно (он уже работает с 16.05.2026). Customer Analytics — это **усилитель** DeepAnalysis, не замена.

   ### Блок 15 — Расширенная статистика заказчика (Customer Analytics v2) 📊 PLANNED

   Базовый `CustomerProfileStats` (Блоки 1-13 ✅) отвечает в основном на вопрос
   «**сколько** закупает» (объёмы, топ-поставщики, топ-ОКПД, % снижения, расторжения, СМП).
   Это половина картины. Читатель статистики — **поставщик**, и он решает по трём вопросам:

   1. **Стоит ли** лезть к заказчику — объём, деньги, категории, тренд.
   2. **Реально ли выиграть** — конкуренция, доля едпоставщика, есть ли «свой» подрядчик.
   3. **Надёжен ли** заказчик — расторжения, оплата, споры.

   Сейчас закрыт в основном (1); ценность — в (2) и (3). Бэклог сгруппирован по стоимости
   реализации (делать сверху вниз).

   **Решение по стратегии (30.05.2026):** не идти по всем пунктам `todo2.txt`
   линейно. Там смешаны три разных класса задач:
   - метрики, которые уже можно посчитать из `Contracts`/`Tenders`;
   - метрики, требующие новых полей/парсеров (`ProcurementMethod`, plan-график, протоколы);
   - отдельные внешние источники (жалобы, арбитраж, поставщики/участники).

   Поэтому делаем **Customer Analytics v2** в два слоя:
   1. **Сначала скелет + быстрые полезные блоки** на текущих данных. Это даст
      резкий рост ценности без новых источников и без риска утонуть.
   2. **Потом отдельными треками** добавляем исторические извещения, plan-график,
      протоколы, Supplier Analytics и внешние источники.

   **Текущее состояние данных (важно для оценки сложности):**
   - Уже есть `Contracts`: закон, заказчик, поставщик, финальная цена, НМЦК где
     удалось найти родительский тендер, `SavingsPercent`, ОКПД, способ закупки
     (`ProcurementMethod`), даты, статус, СМП, расторжение, URL, `DetailsParsedAt`.
   - Уже есть `Tenders`: текущий поток новых тендеров, заказчик, цена, тип,
     статус, регион, лоты, документы, обеспечения, сроки и контактные данные.
   - Уже есть `CustomerProfileStats`: базовые агрегаты, топ-поставщики, топ-ОКПД,
     AI-summary, reliability score, `StatsCompletedAt`.
   - Для **первой версии Customer Analytics v2 новый HTML-парсер не нужен**:
     можно работать с уже собранными `Contracts`/`Tenders`.
   - `ProcurementMethod` уже материализован в `Contract`: новый парсер не нужен,
     поле заполняет `ContractDetailParseJob` из уже существующих detail-парсеров.

   **Матрица “нужен ли новый парсер”:**

   | Фича | Можно сейчас? | Нужен новый парсер? | Комментарий |
   |---|---:|---:|---|
   | Динамика контрактов по месяцам/годам | ✅ | ❌ | `Contract.ConcludedAt`, `FinalPrice` |
   | Сумма контрактов по месяцам/годам | ✅ | ❌ | `FinalPrice` |
   | Распределение 44/223 | ✅ | ❌ | `Contract.LawType` |
   | Распределение по статусам контрактов | ✅ | ❌ | `Contract.Stage` |
   | Активные/завершённые/расторгнутые контракты | ✅ | ❌ | `Stage`, `IsTerminated`, даты |
   | Гистограмма снижения НМЦ | ✅ | ❌ | Только по контрактам с `SavingsPercent` |
   | Доля без снижения | ✅ | ❌ | `SavingsPercent == 0` |
   | Полный список поставщиков заказчика | ✅ | ❌ | `SupplierInn`, `SupplierName`, `FinalPrice` |
   | Распределение по ОКПД | ✅ | ❌ | `OkpdCode`, `OkpdName` |
   | Data completeness | ✅ | ❌ | Считается из `DetailsParsedAt`, `SavingsPercent`, `SupplierInn` |
   | Способ закупки / тип процедуры | ✅ | ❌ | `Contract.ProcurementMethod`, заполняется detail job |
   | Едпоставщик / конкурентная процедура | ⚠️ | ❌ | Нужна классификация строк `ProcurementMethod` |
   | Размещённые / отменённые / неразыгранные тендеры заказчика | ❌ | ✅ | Нужен `CustomerTendersParseJob` по ИНН |
   | Plan-график / бюджет в плане | ❌ | ✅ | Нужен parser plan-графика |
   | Количество участников / допуск / конкуренция | ❌ | ✅ | Нужны протоколы |
   | Жалобы | ❌ | ✅ | Новый источник/раздел |
   | Арбитраж | ❌ | ✅ | Внешний источник |
   | Регионы поставщиков | ⚠️ | ✅/частично | Нужен `SupplierProfile` и регион поставщика |

   **Скелет v2 (сначала):**
   - [x] `CustomerAnalyticsSnapshot` DTO-контракт (`Version=1`) —
     `DataCompleteness`, динамика контрактов, распределения, гистограмма снижения,
     поставщики, ОКПД. ✅ 30.05.2026, покрыто roundtrip-тестами.
   - [x] `AdvancedAnalyticsJson`, `AdvancedAnalyticsVersion`,
     `AdvancedAnalyticsCalculatedAt` в `CustomerProfileStats` + миграция
     `AddCustomerAdvancedAnalytics`. ✅ 30.05.2026.
   - [x] `DataCompleteness`: сколько контрактов найдено, сколько деталей обработано,
     сколько контрактов со снижением НМЦ, сколько с поставщиком, `StatsCompletedAt`.
     Это критично: GPT не должен делать уверенные выводы по недособранной статистике.
     ✅ 30.05.2026: считается в `CustomerAdvancedStatsCalculator` и сохраняется в
     `AdvancedAnalyticsJson`.
   - [x] `CustomerAdvancedStatsCalculator` поверх уже собранных `Contract[]`/`Tender[]`,
     без HTTP и без LLM. ✅ 30.05.2026, покрыто unit-тестами на empty/completeness/
     dynamics/breakdowns/savings/suppliers/OKPD.
   - [x] Интеграция в `CustomerStatsRecalcJob`: typed snapshot сериализуется в
     `CustomerProfileStats.AdvancedAnalyticsJson`, версия и timestamp обновляются вместе
     с базовыми агрегатами. ✅ 30.05.2026.
   - [x] DTO/API для расширенной статистики; Free/Pro-gating как сейчас.
     ✅ 30.05.2026: `CustomerProfileStatsDTO.AdvancedStats` парсит
     `AdvancedAnalyticsJson` в typed `CustomerAnalyticsSnapshot`; существующий
     `GET /api/customers/{inn}` отдаёт snapshot только когда `Stats` доступен Pro.
   - [x] Flutter foundation: Dart-модели для `advancedStats` +
     первый компактный блок `DataCompleteness` на экране заказчика. ✅ 30.05.2026.
   - [ ] Flutter-блоки v2:
     - [x] Распределение по законам и статусам (`lawBreakdown`, `stageBreakdown`) —
       компактная карточка «Структура контрактов». ✅ 30.05.2026.
     - [x] Динамика контрактов по месяцам/годам (`contractDynamics`) —
       компактная карточка последних 6 месяцев без chart-зависимости. ✅ 30.05.2026.
     - [x] Гистограмма снижения (`savingsHistogram`) —
       компактная карточка бакетов без chart-зависимости. ✅ 30.05.2026.
     - [x] Поставщики/ОКПД v2 с долями (`valueSharePercent`) + fallback на старые
       `TopSuppliers`/`TopOkpd`, если snapshot ещё не собран. ✅ 30.05.2026.
   - [x] `CustomerAnalyticsPromptBuilder` — компактный summary для GPT из
     `CustomerAnalyticsSnapshot` без вызова модели: готовность данных, законы,
     статусы, снижение, топ поставщиков и ОКПД. ✅ 30.05.2026, покрыто unit-тестами.
   - [x] Подключить `CustomerAnalyticsPromptBuilder` в `CustomerAiSummaryGptService`:
     payload для GPT теперь содержит `stats.analyticsSummary` вместо сырых
     top-поставщиков/top-ОКПД массивов. ✅ 30.05.2026, покрыто unit-тестом
     `CustomerAiSummaryPromptBuilderTests.IncludesAdvancedCompactSummary`.
   - [x] Подключить `CustomerAnalyticsPromptBuilder` в DeepAnalysis-промпт:
     `TenderAnalysisGptService` теперь использует `DeepAnalysisCustomerHistoryPromptBuilder`,
     который добавляет compact summary v2 + `DataCompleteness` в блок
     «ИСТОРИЯ ЗАКАЗЧИКА». ✅ 30.05.2026, покрыто unit-тестом
     `DeepAnalysisCustomerHistoryPromptBuilderTests.IncludesAdvancedCompactSummary`.
   - [x] `Contract.ProcurementMethod` (`string?`) + миграция
     `AddContractProcurementMethod`; `ContractDetailParseJob` сохраняет способ
     закупки из `Contract44DetailParser.ParseCommonInfo` и
     `Contract223DetailParser.ParseContractInfo`. ✅ 30.05.2026.
   - [x] `CustomerAnalyticsSnapshot.ProcurementMethodBreakdown` — распределение
     способов закупки по количеству и сумме; `CustomerAnalyticsPromptBuilder`
     добавляет этот блок в compact summary для GPT. ✅ 30.05.2026, покрыто
     unit-тестами калькулятора/snapshot/prompt.
   - [x] Flutter: `advancedStats.procurementMethodBreakdown` парсится и показывается
     в карточке «Структура контрактов» как секция «Способы». ✅ 30.05.2026.
   - [x] `ProcurementMethodClassifier`: классификация строк способа закупки в
     `competitive / soleSupplier / unknown` без ложной уверенности по 223-ФЗ
     «иным способам». `CustomerAnalyticsSnapshot.ProcurementTypeBreakdown`,
     GPT compact summary и Flutter-секция «Конкурентность» подключены.
     ✅ 30.05.2026, покрыто unit-тестами классификатора/snapshot/prompt.

   **Важно про поток данных:** Flutter не должен «передавать статистику в GPT».
   Правильный поток: `Contracts/Tenders → CustomerAdvancedStatsCalculator →
   CustomerAnalyticsSnapshot → DB → API → Flutter`. GPT-джобы на бэке читают те же
   агрегаты из БД/DTO напрямую; клиент только отображает результат.

   **MVP Customer Analytics v2 (делать первым, 3-5 рабочих дней на бэк+простые UI-блоки,
   1-2 недели если делать красиво с графиками):**
   - [ ] **Динамика контрактов по месяцам/годам** (`Contract.ConcludedAt`, `FinalPrice`,
     `LawType`) — график активности и суммы.
   - [ ] **Распределение по законам и статусам** (`LawType`, `Stage`) — 44/223,
     исполнение/завершено/расторгнуто.
   - [ ] **Гистограмма снижения НМЦ** (`SavingsPercent`) — без снижения, 0-5%,
     5-15%, 15-30%, 30%+; рядом текстовый вывод.
   - [ ] **Полный список поставщиков заказчика** (`SupplierInn`, `SupplierName`,
     количество, сумма, доля от общего объёма), не только топ-5.
   - [ ] **Актуальные и завершённые контракты заказчика** с ссылкой на контракт/договор.
   - [ ] **Распределение по ОКПД**: сначала топ и группы по первым 2-4 цифрам,
     без попытки полной товарной аналитики.
   - [ ] **DataCompleteness UI**: бейдж/подсказка «статистика основана на N/M
     обработанных контрактах».

   **Мини-блок перед/внутри MVP — материализовать уже доступные поля:**
   - [x] Добавить `Contract.ProcurementMethod` (`string?`) + миграция.
   - [x] В `ContractDetailParseJob` сохранять `ProcurementMethod` из
     `Contract44DetailParser.ParseCommonInfo` и `Contract223DetailParser.ParseContractInfo`.
   - [x] Добавить агрегат `ProcurementMethodBreakdown`: распределение/топ способов
     закупки по сумме и количеству.
   - [x] Вывести `ProcurementMethodBreakdown` на Flutter-экране заказчика в уже
     существующей карточке структуры.
   - [x] Добавить классификатор `ProcurementMethodClassifier`:
     - доля закупок у единственного поставщика;
     - доля конкурентных процедур;
     - unknown bucket для 223-ФЗ «иных способов», где нельзя уверенно классифицировать.
   - [ ] Уточнять словарь классификатора по реальным `ProcurementMethod` из БД:
     новые редкие формулировки сначала должны попадать в `unknown`, потом вручную
     переводиться в `competitive`/`soleSupplier` после проверки.
     30.05.2026: миграция `AddContractProcurementMethod` применена к dev-БД,
     колонка есть, но у старых уже обработанных контрактов `ProcurementMethod`
     пустой (`with_method = 0`), потому что детали парсились до появления поля.
     Добавлен recurring job `contract-procurement-method-backfill`: берёт только
     `DetailsParsedAt != null && ProcurementMethod is null`, качает одну страницу
     common/info, заполняет способ закупки и enqueue'ит `CustomerStatsRecalcJob`
     для затронутых заказчиков. Неудачные попытки отодвигаются через
     `UpdatedAt` и повторяются не чаще `ProcurementMethodBackfillRetryMinutes`
     (default 60), чтобы не молотить одну непарсящуюся карточку.
   - [x] Передать распределение способов закупки в `CustomerAiSummaryJob` и DeepAnalysis-блок
     «ИСТОРИЯ ЗАКАЗЧИКА».

   **Второй этап — исторические извещения заказчика:**
   - [ ] `CustomerTendersParseJob`: по ИНН заказчика собрать исторические тендеры,
     включая размещённые, отменённые, неразыгранные. Сейчас реестр контрактов не даёт
     полной картины спроса: отменённые/неразыгранные могут никогда не стать контрактами.
   - [ ] Поля/агрегаты: размещённые, разыгранные, отменённые, неразыгранные по месяцам.
   - [ ] Соотношение извещений по типам закупок, статусам и законам.
   - [ ] График «План-график / размещённые тендеры / разыгранные тендеры» только
     после появления источника plan-графика.

   **Третий этап — plan-график и бюджет:**
   - [ ] Парсер plan-графика заказчика.
   - [ ] Планируемые затраты, бюджет в plan-графике, разыгранный бюджет по годам.
   - [ ] Годовой бюджет на текущий год: планируемые закупки, из них СМП,
     выполненные закупки, из них СМП.
   - [ ] Среднее распределение средств по месяцам: НМЦ, конечная стоимость,
     планируемые затраты, ожидаемое снижение.

   **Четвёртый этап — конкуренция и участники (тяжёлый, пересекается с 8.6):**
   - [ ] Парсинг протоколов: фактические участники, допуски, отклонения, ценовые
     предложения.
   - [ ] Среднее количество участников на контракт за текущий/прошлый год.
   - [ ] Доля торгов с 1 участником, конкуренция по ценовым диапазонам.
   - [ ] Анализ диапазонов цены: min/medium/max buckets, допуск, среднее число
     участников, среднее снижение.
   - [ ] Только после этого уверенно запускать «Потенциальные участники» как прогноз,
     а не просто «исторические поставщики по похожим закупкам».

   **Отложить до отдельного решения (дорого / новые источники):**
   - [ ] Жалобы/FAS-статистика.
   - [ ] Арбитражная статистика.
   - [ ] Полная товарная аналитика по позициям, а не только ОКПД.
   - [ ] Региональная статистика поставщиков по количеству/сумме — делать после
     появления сущности `SupplierProfile` и нормального определения региона поставщика.

   **✅ Дёшево — из уже спарсенных контрактов (новых полей в парсер НЕ нужно):**
   - [ ] Динамика по годам/кварталам + YoY-тренд (сейчас только `ContractsLast12Months`) → «активность растёт/падает».
   - [ ] Медиана и распределение размера контракта (бакеты <100k / 100k–1M / 1–10M / >10M) + крупнейший контракт. Медиана честнее среднего (`AvgContractValue` искажают выбросы); бакеты показывают «мой ли это размер».
   - [ ] Концентрация поставщиков: доля топ-1 / топ-3 в объёме (индекс монополизации) + доля «повторных» поставщиков → «тут уже всё схвачено?».
   - [ ] Полное распределение по группам ОКПД2 (не только топ-5) + сезонность по месяцам (декабрьский пик бюджета).
   - [ ] Длительность исполнения (`ExecutionEndAt − ExecutionStartAt`), доля досрочно завершённых / прекращённых, средний интервал между закупками.
   - [ ] Доля 44 vs 223 в объёме; распределение снижения (медиана + перцентили, не только `AvgSavingsPercent`).

   **🔧 +1–2 поля в парсер контрактов (средняя цена, большая отдача):**
   - [x] **`Contract.ProcurementMethod`** (способ определения поставщика: аукцион / конкурс / котировки / **единственный поставщик**). ✅ 30.05.2026: поле, миграция, сохранение из detail parsers, `ProcurementMethodBreakdown`, `ProcurementTypeBreakdown` (`competitive`/`soleSupplier`/`unknown`) в v2 snapshot, Flutter и GPT compact summary.
   - [ ] Регион поставщика (свой/чужой относительно заказчика) → есть ли преференция местным.
   - [ ] Допсоглашения / рост цены после заключения → «дозаказывают» или «занижают НМЦК на торгах».

   **📋 Через протоколы (пересекается с блоком 8.6 / S7) — закрывает вопрос (2):**
   - [ ] Среднее число участников (заполнит пустой `AvgParticipantsPerContract`) + доля несостоявшихся (1 участник) → где легко зайти.
   - [ ] % побед новичков vs постоянный подрядчик → «пробиваемость».
   - [ ] Реальное снижение в ходе торгов; отклонённые заявки и причины → насколько придирчивая комиссия.

   **🌐 Внешние источники (дорого, отдельный трек, но «вау») — вопрос (3):**
   - [ ] РНП: попадали ли поставщики заказчика в реестр недобросовестных → насколько легко «вносит в чёрный список».
   - [ ] Арбитраж / ФАС (kad.arbitr, жалобы) + оплата/просрочки → counterparty-риск.

   **🚀 Killer-фичи (сравнительный контекст, отстройка от Тендерплана):**
   - [ ] Перцентиль среди похожих (регион + ОКПД): «в топ-10% по объёму в регионе».
   - [ ] Бенчмарк снижения: «у него 5% против 12% по рынку категории» = низкая конкуренция = возможность.
   - [ ] Тип/уровень заказчика (ФОИВ / регион / муниципалитет; бюджетник / ГУП / госкорп) + ведомственный «куст» связанных заказчиков.
   - [ ] «Под тебя»: match ОКПД заказчика с профилем поставщика → «покупает то, что ты продаёшь, на X млн/год, последняя закупка N дней назад».

   #### Шаги реализации (для каждого среза)
   1. **Поля:** расширить `CustomerProfileStats` (числовые / JSON-агрегаты) и при необходимости `Contract` (`ProcurementMethod`) → миграция (безопасный `defaultValue`).
   2. **Калькулятор:** дополнить `CustomerStatsCalculator.Calculate` (один проход по `Contract[]`, без N+1). Для 🔧 — сперва парсер.
   3. **API/DTO:** добавить поля в `CustomerAnalyticsDTO`; Free/Pro-гейтинг как сейчас (Free — факт, Pro — детали).
   4. **UI:** новые блоки на экране заказчика; группировать; каждая метрика — с подсказкой «что это значит».
   5. **AiSummary:** новые сигналы передавать в промпт, чтобы текст переводил цифры в вывод.

   #### Приоритет и предостережение
   - **Порядок:** сначала ✅-блок (обогащает почти бесплатно) + `ProcurementMethod` из 🔧 (структурно разблокирует конкуренцию); затем 📋 (вместе с 8.6); 🌐 и 🚀 — позже.
   - **Не перегружать:** каждое поле = парсинг + хранение + пересчёт + место на экране. Лучше **10 сигналов, на которые поставщик реально смотрит**, чем 40 vanity-чисел. `AiSummary` обязан переводить цифры в вывод.

   ---

8.6. **🏗️ Supplier Analytics / Potential Participants — досье поставщиков и вероятные участники (Pro-фича, после стабилизации Customer Analytics)**

   ### Цель и обоснование

   Аналог блока "Заказчики", но со стороны рынка поставщиков. Пользователь должен понимать не только "надёжный ли заказчик", но и **кто может прийти на этот тендер**, насколько сильны эти участники, как часто они выигрывают похожие закупки и до какого снижения цены рынок обычно падает.

   Это конкурентная фича уровня Tenderplan:
   - на странице тендера: блок "Потенциальные участники" / "Исторические конкуренты";
   - на карточке поставщика: победы, участия, допуски, среднее снижение, заказчики, ОКПД, регионы, текущие контракты;
   - в DeepAnalysis: более точный `expectedBidders`, `competition.total`, pricing guidance и риски конкуренции.

   **Важное продуктовое правило:** пока у нас есть только победители из реестра контрактов, блок называем честно — **"Исторические поставщики по похожим закупкам"** или **"Вероятные конкуренты"**. Название **"Потенциальные участники"** используем только после парсинга протоколов, где видны не только победители, но и проигравшие участники/допуски/ценовые предложения.

   ### Источники данных

   **Этап 1 (доступен из текущего pipeline):**
   - `Contracts.SupplierInn/SupplierName` — победители контрактов;
   - `Contracts.OkpdCode/OkpdName` — что поставляли;
   - `Contracts.CustomerInn` — каким заказчикам поставляли;
   - `Contracts.InitialPrice/FinalPrice/SavingsPercent` — среднее снижение;
   - `Contracts.Stage/IsTerminated/IsSmp/ExecutionEndAt` — исполнение, СМП, расторжения.

   **Этап 2 (нужен для настоящих "участников"):**
   - протоколы закупок (`document-info`/документы протоколов) — участники, допуск/отклонение, ценовые предложения, победитель;
   - результаты процедур на карточке закупки, если ЕИС показывает табличные данные без PDF/XLS;
   - ЕГРЮЛ/ЕГРИП или карточка организации ЕИС — справочные данные по поставщику;
   - РНП/жалобы/арбитраж/банковские гарантии — позже, отдельными источниками.

   ### Архитектура — как у Customer Analytics

   ```
   ContractDetailParseJob → Contract.SupplierInn/SupplierName
        ↓
   UpsertSupplierJob (on-demand) → SupplierProfile
        ↓
   SupplierContractsBackfillJob / SupplierContractsRefreshJob → история побед поставщика
        ↓
   SupplierStatsCalculator → SupplierProfileStats
        ↓
   SupplierAiSummaryJob → GPT-портрет поставщика
        ↓
   TenderPotentialParticipantsJob → кандидаты для конкретного Tender
        ↓
   DeepAnalysisJob использует supplier/participant context
   ```

   ### Два независимых трека

   **Трек A — "Участник" как сущность и сбор данных.** Это относительно прямолинейная часть: как Customer Analytics, только для поставщиков/участников. Собираем справочник, историю побед, статистику и экран поставщика. В UI можно говорить "Участник", но в БД лучше разделить:
   - `SupplierProfile` — организация/ИП как субъект рынка;
   - `TenderParticipant` — факт участия конкретного поставщика в конкретной закупке (появится после протоколов).

   **Трек B — алгоритм потенциальных участников.** Это рискованная часть. Нельзя просто попросить GPT "угадай участников" — будет галлюцинация. Сначала строим детерминированный matching/scoring по фактам, валидируем на истории, показываем результат только при достаточной уверенности. GPT на первом этапе **только объясняет** почему кандидат попал в список, но не принимает решение сам.

   ### Трек A — сущность "Участник" и сбор данных

   #### Блок S1 — Сущности и БД

   - [ ] `SupplierProfile`
     - `Id`, `Inn` (unique), `Kpp`, `Ogrn`, `Name`, `ShortName`, `LegalForm` (`ООО/ИП/АО/...`), `Address`, `RegisteredAt`;
     - `OkvedsJson`, `ContactEmail`, `ContactPhone`;
     - `ProfileSyncedAt`, `ContractsSyncedAt`, `StatsCompletedAt`, `SyncStatus`, `CreatedAt`.
   - [ ] `SupplierProfileStats` (1:1)
     - `TotalWins`, `TotalWinValue`, `WinsLast12Months`;
     - `AvgSavingsPercent`, `AvgContractValue`, `MedianContractValue` (если легко);
     - `UniqueCustomersCount`, `TopCustomersJson`, `TopOkpdJson`, `TopRegionsJson`;
     - `SmpContractsCount/Percent`, `TerminatedContractsCount/Percent`, `ActiveContractsCount/Value`;
     - `AvgExecutionDelayDays` — только если позже появится источник фактического исполнения;
     - `AiSummary`, `ReliabilityScore`, `RedFlagsJson`, `AiSummaryGeneratedAt`, `CalculatedAt`.
   - [ ] **Фаза 1 (без протоколов): НЕ персистим `TenderPotentialParticipant`.**
     Считаем top кандидатов on-demand из уже сохранённых `Contracts` и кэшируем
     в Redis/memory с TTL (например, 24 часа). Причины:
     - формула scoring будет меняться по итогам backtesting — старые строки
       мгновенно протухают, а удалять/пересчитывать миллионы строк дорого;
     - tenders × top-10 × срок жизни = миллионы строк за полезность, которую
       можно собрать запросом;
     - персистенция намекает «мы знаем участников» — это обещание, которого
       без протоколов нельзя давать.
   - [ ] **Фаза 2 (с протоколами): вводим `TenderPotentialParticipant`**
     - `TenderId`, `SupplierProfileId`, `SupplierInn`, `SupplierName`;
     - `Source` (`contracts_history` / `protocols` / `manual`);
     - `ParticipationProbability` (0-100), `ExpectedSavingsPercent`, `ExpectedPrice`;
     - `Reason` — короткое объяснение: "5 побед по ОКПД 43.21 в Москве за 12 мес.";
     - `MatchedOkpdCode`, `MatchedRegionCode`, `MatchedCustomerInn`;
     - `CalculatedAt`.
   - [ ] В будущем (Фаза 2): `TenderParticipant` — фактические участники из протоколов
     - `TenderId`, `SupplierInn`, `SupplierName`, `Admitted`, `RejectedReason`, `BidPrice`, `Rank`, `IsWinner`, `ProtocolDate`.

   #### Блок S2 — UpsertSupplierJob

   - [ ] Триггер из `ContractDetailParseJob`: когда появился `SupplierInn`, enqueue `UpsertSupplierJob(supplierInn)`.
   - [ ] Парсер карточки организации/поставщика по ИНН:
     - сначала переиспользовать `CustomerOrganizationParser`, если ЕИС отдаёт одинаковую структуру для организации;
     - если структура отличается — вынести общий `OrganizationInfoParser` и thin wrappers `CustomerOrganizationParser`/`SupplierOrganizationParser`.
   - [ ] `SyncStatus = ok/not_found/blocked`.
   - [ ] Observability: каждый parser возвращает `ParseResult<SupplierProfile>`, snapshot при structural/semantic failures.

   #### Блок S3 — История побед поставщика

   - [ ] Минимальный путь: строить историю поставщика из уже сохранённых `Contracts`, где `SupplierInn = inn`.
   - [ ] Backfill: `SupplierContractsBackfillJob` находит поставщиков из `Contracts` без `SupplierProfileStats` и пересчитывает их пачками.
   - [ ] Refresh: `SupplierContractsRefreshJob` раз в сутки/неделю пересчитывает активных поставщиков, если появились новые контракты.
   - [ ] Не качать "всю РФ": работаем только с поставщиками, которые реально встречаются в наших тендерах/контрактах.
   - [ ] **Throttling и batching (обязательно ДО первого прогона на проде).**
     На текущих объёмах в `Contracts` уже ~50k уникальных `SupplierInn`. Без
     ограничений Backfill забьёт Hangfire очередь и/или получит бан от ЕИС:
     - `BatchSize` (config `Supplier:BackfillBatchSize` default 50): coordinator
       enqueue’ит не более N `UpsertSupplierJob` за тик;
     - `SemaphoreSlim(2)` на одновременные HTTP к zakupki (как в CustomerJobs);
     - `DelayBetweenRequestsMs` (default 2000) между страницами;
     - per-supplier `[DisableConcurrentExecution]` чтобы не дублировать работу;
     - метрики прогресса по аналогии с заказчиками: `SupplierProfile.ProfileSyncedAt`,
       `ContractsSyncedAt`, `StatsCompletedAt`, `SyncStatus`. По ним координатор
       видит, кого ещё не пересчитывали.

   #### Блок S4 — SupplierStatsCalculator

   - [ ] Чистая функция по аналогии с `CustomerStatsCalculator`:
     ```csharp
     SupplierProfileStats Calculate(
         Guid supplierProfileId,
         IReadOnlyList<Contract> wonContracts,
         DateTime nowUtc);
     ```
   - [ ] Агрегаты:
     - победы/сумма/средний контракт;
     - среднее снижение цены;
     - топ заказчиков;
     - топ ОКПД;
     - топ регионов;
     - доля СМП;
     - активные/завершённые/расторгнутые контракты.
   - [ ] `StatsCompletedAt`: только когда профиль поставщика синхронизирован и история побед пересчитана.
   - [ ] Unit-тесты: empty, single, many customers, top okpd, savings null, terminated/active.

   ### Трек B — алгоритм потенциальных участников

   #### Принципы, чтобы не накосячить

   - [ ] **Не использовать GPT как источник истины.** GPT не выбирает участников из воздуха. Он получает уже рассчитанный список кандидатов + факты и формирует короткое человеческое объяснение.
   - [ ] **Два режима UI:**
     - до протоколов: "Исторические поставщики по похожим закупкам";
     - после протоколов и валидации: "Потенциальные участники (прогноз)".
   - [ ] **Confidence gate:** если данных мало или top-кандидаты слабые — блок не показываем. Лучше пусто, чем мусор.
   - [ ] **Backtesting обязателен:** перед продом прогоняем алгоритм на старых завершённых тендерах, где фактические участники/победитель уже известны. Метрика: попал ли победитель/участник в top-5/top-10.
   - [ ] **Не штрафовать тендер за отсутствие кандидатов.** Отсутствие данных ≠ низкая конкуренция. В DeepAnalysis это должно быть `unknown`, а не "конкурентов нет".

   #### Блок S5 — Candidate Matching v1 (без протоколов, только победители)

   - [ ] `TenderPotentialParticipantsJob` запускается после `HtmlParseJob`/`LotsParseJob`/`DeepAnalysisJob` или отдельным recurring.
   - [ ] Candidate generation (широкий recall):
     - поставщики с победами по тому же `OkpdCode`;
     - поставщики с победами по prefix `OkpdCode` (`43.21.*`, `41.20.*`);
     - поставщики с победами у этого заказчика;
     - поставщики с победами в регионе поставки/заказчика;
     - поставщики с похожим ценовым диапазоном.
   - [ ] Feature scoring по каждому кандидату. **Каждый xxxScore нормализуется в [0..1].**
     Без явной нормализации формула не воспроизводится — backtesting будет давать
     разные результаты от запуска к запуску. Стартовые правила:
     - `okpdScore`: exact 6-digit match = 1.0; 4-digit prefix = 0.7; 2-digit
       prefix = 0.4; только текстовая близость без кода = `min(0.3, textScore)`.
     - `textScore`: Jaccard или cosine по биграммам ключевых слов title/lot/description.
       Стоп-слова и общие слова («поставка», «оказание услуг», «работы») удалить.
       0..1 напрямую.
     - `regionScore`: same region = 1.0; same federal district = 0.6; supplier
       работает в 3+ регионах = 0.4 (федеральный); иначе 0.
     - `priceBandScore`: `exp(-|ln(tenderInitialPrice) − ln(supplierMedianFinalPrice)|)`.
       Если у поставщика < 3 контрактов с FinalPrice — score = 0 (нет базы).
     - `customerHistoryScore`: `min(1, winsWithThisCustomer / 3)` — инкумбент-бонус
       насыщается на 3 победах, иначе мы топим в incumbent-bias.
     - `recentActivityScore`: `winsLast12Months / max(3, totalWins)` — для активных
       это близко к доле новых побед; для спящих автоматически даёт 0.
     - `procedureScore`: same lawType+procedureType = 1.0; same lawType = 0.6;
       другой lawType = 0.2. SMP-флаг как дополнительный 0.1 бонус.
     - `supplierStrengthScore`: `min(1, totalWinsInOkpd / 10)`, но если доля
       побед у одного заказчика > 70% — клип сверху до 0.5 (монопольный
       перекос: поставщик скорее «карманный», чем рыночный).
     - `negativeSignals`: `negativePenalty` = `0.1 × terminatedContracts/totalContracts
       + 0.05 × emptyExecutionContracts/totalContracts`, клип в [0..0.3].
   - [ ] Жёсткие cutoffs ДО feature scoring (исключают кандидата целиком, а не штрафуют):
     - последняя победа > 24 месяцев назад → дроп;
     - `procurementMethod = SingleSupplier` у tender → не показываем блок (нет конкуренции);
     - у поставщика < 3 контрактов всего → дроп (нет базы для прогноза).
   - [ ] Начальная формула без ML:
     ```text
     rawScore =
       0.30 * okpdScore +
       0.15 * textScore +
       0.15 * regionScore +
       0.15 * priceBandScore +
       0.10 * customerHistoryScore +
       0.10 * recentActivityScore +
       0.05 * procedureScore -
       negativePenalty
     ```
     Потом нормализуем в `ParticipationProbability = 0..100`.
   - [ ] `ExpectedSavingsPercent`:
     - медиана снижения поставщика по похожим контрактам;
     - fallback: медиана по ОКПД+региону;
     - fallback: медиана по заказчику;
     - если данных мало — null, а не выдуманное число.
   - [ ] `ExpectedPrice = InitialPrice * (1 - ExpectedSavingsPercent/100)` только если есть `InitialPrice` и confidence достаточный.
   - [ ] `Reason` формируется из top-фичей, не из фантазии:
     - "4 победы по ОКПД 43.21 в Москве за 18 мес.";
     - "2 контракта у этого заказчика";
     - "среднее снижение по похожим контрактам 12%".
   - [ ] Show/hide thresholds:
     - показывать блок только если есть минимум 3 кандидата с `ParticipationProbability >= 60`;
     - top-1 должен иметь score хотя бы 70 или сильный customer/okpd match;
     - если суммарно меньше 5 похожих исторических контрактов — блок скрыть.
   - [ ] Хранить top-10/top-20 кандидатов на тендер, чтобы не раздувать БД.

   #### Блок S6 — Backtesting и калибровка алгоритма

   - [ ] Собрать выборку завершённых тендеров, где известен победитель (`Contract.TenderRegNumber → Tender.ExternalId`).
   - [ ] Для каждого такого тендера симулировать "на дату публикации":
     - использовать только контракты/победы, которые существовали до `Tender.PublishedAt`;
     - не подглядывать в будущий победивший контракт.
   - [ ] Метрики качества:
     - `winnerInTop5`, `winnerInTop10`;
     - `avgRankOfWinner`;
     - **`newcomerRecall`** — доля тендеров, где победитель НЕ был в топ-3 побед
       у этого заказчика, но попал в top-5 кандидатов. Защищает от incumbent-bias:
       тривиальная стратегия «всегда показывай 5 победителей у заказчика» завалит
       эту метрику, а winnerInTop5 при этом будет фейково высокой.
     - **`incumbentLift`** — отношение `winnerInTop5` нашего алгоритма к baseline
       «топ-5 побед у этого заказчика». Если lift < 1.2× — алгоритм не нужен,
       baseline и так работает. Если 1.2–1.5× — есть смысл, но скромно. > 1.5× —
       алгоритм даёт реальную ценность поверх инкумбентов.
     - coverage: для какого процента тендеров алгоритм вообще решился показать блок;
     - precision-like ручная проверка top-5 на 50-100 тендерах.
   - [ ] Подбирать веса/thresholds по backtesting, а не на глаз.
   - [ ] Если качество слабое — оставить фичу в режиме "Исторические поставщики", не выпускать как "Потенциальные участники".

   #### Блок S7 — Протоколы и фактические участники (настоящая версия фичи)

   - [ ] Найти стабильные источники участников:
     - HTML-таблицы результатов, если есть;
     - PDF/DOCX/XLS протоколы из `DocumentLinksParseJob`;
     - Excel-протоколы — парсить структурно; PDF/DOCX — через `DocumentTextExtractor` + правила/LLM только если надо.
   - [ ] `TenderParticipantsParseJob`:
     - парсит участников по конкретному тендеру;
     - сохраняет `TenderParticipant[]`;
     - помечает `ParticipantsParsedAt`.
   - [ ] После появления фактических участников пересчитать:
     - supplier stats: `Participations`, `Admissions`, `WinRate`, `AvgBidSavings`;
     - tender competition stats: реальное число участников/допущенных.
   - [ ] Только после этого можно уверенно называть блок **"Потенциальные участники"**.

   #### Блок S8 — AI-портрет поставщика

   - [ ] `SupplierAiSummaryGptService` — отдельный GPT-сервис, не раздувать `GptService`.
   - [ ] `SupplierAiSummaryJob`:
     - запускается только при `SupplierStats.StatsCompletedAt != null`;
     - delta-trigger как у заказчиков: новые победы/участия, изменение win-rate/savings, red flags;
     - бюджет guard, min data threshold.
   - [ ] **Общий `AiSummaryRegenerationPolicy` (Core) между customer и supplier.**
     `CustomerAiSummaryService.ShouldRegenerate` уже описывает delta-trigger:
     min contracts, delta absolute, delta percentage inverse, savings anomaly
     threshold. Вместо копипасты этой логики в supplier, выносим в общий
     сервис/интерфейс:
     ```csharp
     public interface IAiSummaryRegenerationPolicy<TStats>
     {
         bool ShouldRegenerate(TStats current, TStats? previous,
             AiSummaryThresholds thresholds);
     }
     ```
     Свойства, по которым считается delta, передаём через accessor-функции
     или базовый интерфейс `IBaselineStats { int TotalCount; decimal? AvgSavingsPercent; }`.
     Конфиг-ключи тоже общие: `Customer:AiSummary*` и `Supplier:AiSummary*`
     биндятся в один `AiSummaryThresholds`. Это закрывает риск 3 копипаст
     (customer / supplier / в будущем — product / region) ещё до того, как
     они появятся.
   - [ ] Prompt:
     - не делать юридических утверждений без фактов;
     - выделять специализацию, типичный чек, регионы, заказчиков, стиль снижения цены;
     - если данных мало — прямо писать "данных недостаточно".

   #### Блок S9 — AI-объяснение кандидатов

   - [ ] `PotentialParticipantsExplanationService` или метод внутри отдельного `SupplierCompetitionGptService`.
   - [ ] Вход: top candidates + structured facts (`featureScores`, `matchedContracts`, `supplierStats`), не сырой произвольный текст.
   - [ ] Выход:
     - 1 короткое предложение на кандидата;
     - общий вывод по конкуренции;
     - `confidenceLabel`: `low/medium/high`.
   - [ ] Жёсткие правила prompt:
     - не добавлять фактов, которых нет во входных данных;
     - не писать "точно участвует";
     - формулировать вероятностно: "похож на вероятного участника", "исторически часто выигрывал похожее";
     - если confidence low — честно сказать "данных недостаточно".
   - [ ] **Programmatic anti-hallucination check (обязательно перед показом ответа).**
     Проверять prompt'ом нельзя — нужно проверять кодом:
     - все имена/ИНН в ответе должны дословно (или через нормализацию case+пробелы)
       присутствовать во входных `matchedContracts` / `supplierStats`;
     - все числа (% снижения, число побед, года) должны совпадать с входными
       в пределах ±1 по последней значащей цифре или быть `~`-форматированными
       («около 12%»);
     - запрещённые формулировки regex'ом: «гаранти», «точно участ», «обязательно
       выигра», «надёжный поставщик» — если попало, отбрасываем ответ.
     При фейле check'а — fallback на шаблонный reason из top-фичей, GPT-ответ не
     показываем. Логируем как `gpt.hallucination_rejected` в parser-health, чтобы
     отслеживать частоту срабатывания.
   - [ ] **Gate на включение GPT-объяснения.** GPT подключаем только когда:
     - первый релиз (Фаза 1) — БЕЗ GPT, только шаблонный reason из top-фичей;
     - после backtesting (S6) с `winnerInTop10 ≥ 60%` и `incumbentLift ≥ 1.3` —
       можно включать GPT-объяснение поверх шаблонного reason;
     - если метрики просели после релиза — откатываем на шаблон без GPT.

   #### Блок S10 — Интеграция в DeepAnalysis

   - [ ] В `TenderAnalysisGptService.BuildTenderFactsBlock` добавить компактный блок:
     ```
     ВЕРОЯТНЫЕ КОНКУРЕНТЫ:
     - ООО "..." — 7 похожих побед, среднее снижение 12%, Москва/МО, вероятность 78%
     - ИП "..." — 4 похожих побед, среднее снижение 21%, часто работает с этим заказчиком
     ```
   - [ ] DeepAnalysis правила:
     - не превращать список кандидатов в абсолютную истину;
     - использовать как сигнал для `competition.expectedBidders`, `competition.total`, pricing/risk comments;
     - если данных мало — competition не штрафовать автоматически.
   - [ ] Детерминированный post-processing:
     - если есть 5+ сильных кандидатов — поднять competition signal;
     - если кандидатов нет, но stats incomplete — не делать вывод "конкуренции нет".

   #### Блок S11 — API + Flutter

   - [ ] Backend:
     - `GET /api/suppliers/{inn}` → профиль + stats + AI summary;
     - `GET /api/tenders/{id}/potential-participants` → top candidates;
     - Free: locked/teaser, Pro: полный список.
   - [ ] Flutter:
     - на `TenderScreen`: секция "Вероятные участники" после документов/перед AI-анализом;
     - карточка участника: имя, вероятность, среднее снижение, ожидаемая цена, причина попадания;
     - клик → `SupplierScreen`;
     - `SupplierScreen`: как `CustomerScreen`, но метрики поставщика (победы, участия, допуски, win-rate, avg savings, топ заказчики/ОКПД/регионы).
   - [ ] UI-copy:
     - этап 1: "Исторические поставщики по похожим закупкам";
     - этап 2 после протоколов: "Потенциальные участники (прогноз)".

   #### Блок S12 — Free/Pro и бюджет

   - [ ] Free:
     - видит teaser: "Найдено N вероятных участников";
     - без имён/деталей или top-1 без статистики (решить на paywall этапе).
   - [ ] Pro:
     - полный список кандидатов;
     - SupplierScreen;
     - supplier context в DeepAnalysis.
   - [ ] GPT-бюджет:
     - первый этап candidate matching без GPT;
     - GPT только для supplier summary и только после накопления достаточных данных;
     - reuse/caching как у CustomerAiSummary.

   ### Риски и ограничения

   - **Победители ≠ участники:** без протоколов мы видим только тех, кто выиграл, а не всех кто ходил. Поэтому на этапе 1 формулировка должна быть осторожной.
   - **ОКПД слишком широкий:** prefix match может давать шум. Нужны price band + регион + заказчик + текстовые признаки.
   - **223-ФЗ неполный:** supplier/participant data может отсутствовать; UI должен показывать "недостаточно данных", а не нули.
   - **Rate-limiting ЕИС:** supplier backfill должен быть on-demand и batch-limited.
   - **Юридическая аккуратность:** не писать "аффилирован", "конфликтный", "серый" без официального источника.

   ### Минимальный полезный MVP этой фичи

   - [ ] `SupplierProfile` + `SupplierProfileStats`
   - [ ] stats из уже сохранённых `Contracts`
   - [ ] `TenderPotentialParticipantsJob` на основе похожих побед
   - [ ] Pro-only блок на `TenderScreen`: top-5 исторических поставщиков
   - [ ] Без протоколов, без AI-предсказания участия, без SupplierAiSummary на первом шаге

9. **💎 Разделение фич Free / Pro в коде (после MVP)**

   Поля `User.IsPro` и `User.ProExpiresAt` уже есть в БД. Нужно:
   - [x] Хелпер `IsUserPro(User u)` — `PlanLimits.HasActivePro(user)` проверяет `IsPro && ProExpiresAt > now`.
   - [-] Атрибут `[ProOnly]` — решили не делать, inline `PlanLimits.HasActivePro` достаточен.
   - [x] **Deep Analysis — только для Pro.** `TenderController.StripDeepAnalysis` обрезает deep-поля для Free на `GET /api/tenders/{id}` и `TendersFeed`.
   - [x] **Лимиты профилей.** Free = 1, Pro = 10. `SearchProfileService.CreateProfile` + `SearchProfileLimitException` → 403 `profile_limit`.
   - [x] **Чат-лимит.** Free = 5 сообщений/день (`PlanLimits.FreeDailyChatLimit`, `DailyChatCount` + `ChatCountResetAt`), Pro — без лимита. Реализовано в `GptController`.
   - [x] **Регионы.** Free = 1 регион (`PlanLimits.FreeRegionCodesLimit`), Pro — без лимита. `SearchProfileService.UpdateProfile` + `RegionCodesLimitException` → 403 `region_limit`.
   - [x] **Персональный scoring (`PersonalTenderScore`)** — только для Pro. Free получает `Scores = null`.
   - [x] **Принудительный reanalysis** — `POST /api/tenders/{id}/request-reanalysis` доступен только Pro + rate-limit 5/день.
   - [ ] На фронте: paywall-плашки в местах где Free упирается в лимит, с CTA «Оформить Pro».

10. **🔐 Single-device session — защита от abuse подписки**

   *Проблема:* один Pro-аккаунт можно расшарить между 5 людьми, они скачают приложение, войдут с одной почты/пароля → 5 человек платят 0 ₽ вместо 5 × 699 ₽. Это распространённый abuse подписочных моделей.

   *Цель:* активная сессия только на одном устройстве одновременно. Войти на втором — первый автоматически логаутится.

   **Подход (стандартный для подписочных приложений):**
   - На бэке добавить таблицу `UserDevice(Id, UserId, DeviceId, DeviceName, JwtId, LastSeenAt, CreatedAt)` — текущее активное устройство юзера.
   - При логине: фронт генерирует/читает уникальный `DeviceId` (UUID, сохраняется в `flutter_secure_storage` или из FirebaseInstanceId). Шлёт его в `/api/auth/login` вместе с email/password.
   - Бэк: при login — `UPDATE UserDevice SET DeviceId=new, JwtId=new_jwt_id WHERE UserId=X`. Новый JWT привязывается к JwtId.
   - Каждый запрос с JWT проверяет middleware: «есть ли в UserDevice запись с этим JwtId?». Если нет (значит юзер залогинился на другом устройстве и JwtId перетёрт) → 401 + payload `{reason: "device_changed"}`.
   - На фронте — при 401 с этим reason: разлогинить, показать модалку «Вы вошли с другого устройства».

   **Подводный камень:** надо предусмотреть legitimate сценарии — юзер сменил телефон, переустановил приложение → старый device пропал, новый зашёл. Это и так покрывается логикой выше (любой новый login перетирает старого). Главное — UX-сообщение «вы вошли с другого устройства» не должно вызывать панику.

   **Альтернатива (мягче):** разрешить N=2 устройств одновременно (телефон + планшет). Но это даёт каждому шерящему «2 слота» → меньшая защита. Standard practice (Netflix-style) — 1 активная сессия для базового тарифа.

   **Когда делать:** после первой Pro-выручки и появления первых случаев шеринга. Не делать преждевременно — добавляет UX-трение.

11. **🌐 Сайт smarttenderai.ru + регистрация/вход + покупка подписки**

   Сайт нужен для двух сценариев одновременно:
   - **Маркетинговый лендинг** — описание продукта, скриншоты, кнопки скачать в App Store / Google Play / RuStore.
   - **Web-checkout** — для билда `STORE=external` (App Store + Google Play) показываем юзеру что оплата на сайте (см. дуальную модель оплаты, этап 6.7). Юзер регистрируется/входит → покупает Pro через ЮKassa → бэк ставит `IsPro=true` → при следующем заходе в приложение Pro активирован.

   **Минимальный набор страниц:**
   - `/` — лендинг
   - `/login`, `/register` — те же endpoints что в приложении (`POST /api/auth/login`, `POST /api/auth/register`)
   - `/account` — личный кабинет (Pro статус, дата окончания, история платежей)
   - `/checkout` — оплата Pro через ЮKassa (получает JWT из cookie/localStorage)
   - `/privacy`, `/terms` — обязательны для магазинов и платежей

   **Стек (рекомендация):** Next.js + Vercel. Бесплатный хостинг, SSR, простой deploy. Бэкенд тот же что у мобилки — ходит на `https://api.smarttenderai.ru` (или текущий VPS).

   **Дополнительная задача — In-App Purchase для RuStore-билда.** В то время как `STORE=external` шлёт юзера на сайт, `STORE=rustore` должен иметь in-app покупку Pro прямо в приложении через RuStore Billing SDK. Это требует Flutter package `flutter_rustore_billing` + интеграция на бэке для верификации покупки.

   **Порядок:**
   1. Сделать сайт-визитку (`/`, `/privacy`, `/terms`) — нужен ДО подачи приложения в магазины.
   2. Добавить `/login`, `/register`, `/account` (когда заработает базовая авторизация).
   3. Добавить `/checkout` с ЮKassa (когда заработает базовый billing на бэке).
   4. Параллельно — RuStore Billing в приложении.

### 🧩 Участники/конкуренция заказчика (Tier 2) — scaffolded, джоб отложён

**Статус:** задел готов, тяжёлый сбор данных отложён до первых клиентов (причина — масштаб).

**Уже built (ноль рантайм-стоимости):**
- Поля `ParticipantsCount` (подано), `AdmittedCount` (допущено), `ParticipantsParsedAt` (маркер) на `Tender` и `Contract` — миграция `AddProtocolParticipants`.
- Парсер `ProtocolParticipantsParser` (`Sources/Goszakupki/`): из `protocol-bid-list.html` достаёт «Подано заявок N (соответствует M; отклонено K)». 4 теста.
- Проводка вниз уже есть: `AvgParticipantsPerContract` → сигнал «Конкуренция» в `_VerdictCard` + GPT (`expectedBidders`, история заказчика).

**Отложено — только Шаг 3 (джоб).** Оркестрация подтверждённой 3-хоповой цепочки на закупку:
`common-info (generic /order/notice/view/, редирект даёт код процедуры) → {proc}/view/supplier-results.html (protocolId подведения итогов) → {proc}/view/protocol/protocol-bid-list.html (сводка)`. Подтверждено на 44-ФЗ ЭА (ea20); конкурс/котировки и 223-ФЗ — best-effort.

**Почему отложено:** у 100+ заказчиков по ~10к договоров → ~1 млн разборов × 3 запроса. Полный бэкфилл нереален и не нужен.

**План при возобновлении (медленно/безопасно):**
- **A — лента:** участники для завершённых `Tender` (`ParticipantsParsedAt==null`), малый батч; со временем покрывает большинство заказчиков (они повторяются на многих тендерах).
- **B — точечно:** 20–30 свежих договоров на заказчика (кэп «достаточно образцов ≈15»), не вся история.
- **Дозировка:** консервативно (A `*/15` batch 5, B `*/30` batch 5, delay 2с) ≈ +1.5 req/мин сверх текущего.
- **Шаг 4:** агрегировать участников и из тендеров (ветка A), а не только из контрактов — тогда дорогой B можно держать минимальным/выключенным.

**Пока не возобновлено:** «Конкуренция» в карточке работает на прокси `contractsWithoutSavingsPercent` (% договоров без снижения) — пользователь разницы не видит.

### 🔴 Перед деплоем (блокеры)

**Безопасность:**
- [ ] Закрыть Hangfire dashboard авторизацией (`/hangfire` сейчас открыт)
- [x] `OpenAI:ApiKey` из `appsettings.json` → user-secrets для локалки (для прода — env-переменные на VPS)
- [x] `Jwt:Key` в user-secrets (минимум 32 символа для HS256)
- [x] `ConnectionStrings:DefaultConnection` в user-secrets
- [x] `appsettings.json` без реальных секретов (`SET_IN_USER_SECRETS` placeholder'ы). На прод нужны env-переменные с двойным подчёркиванием: `Jwt__Key`, `OpenAI__ApiKey`, `ConnectionStrings__DefaultConnection`.
- [x] Капча на `/auth/send-code` — Cloudflare Turnstile (invisible). На `/login` пока нет
- [x] Привязать политику `"auth"` к `/login` через `[EnableRateLimiting("auth")]`
- [ ] ForwardedHeaders middleware для реального IP за прокси
- [x] Newtonsoft.Json 11.0.1 → ≥13.0.1 (CVE) — пакет больше не используется в csproj
- [ ] Refresh tokens + logout + revoke

**Функциональность:**
- [x] Парсинг тендеров: `test_rss.xml` → HttpClient → RSS (10-лимит) → HTML-поиск через `SearchPagesJob` (оба закона, все стадии)
- [ ] **Поднять `recordsPerPage=_10` → `_100` в [SearchPagesJob.cs](TenderAI.Infrastructure/Jobs/SearchPagesJob.cs) перед продакшн-релизом.** Сейчас `_10` чтобы не разорять GPT-бюджет на dev (каждый новый тендер → ScoringJob + потенциально DeepAnalysisJob). На проде `_100` даст top-100 на каждый закон = 200 тендеров за тик `*/5 мин`, покроет реальный поток с запасом.
- [x] OpenAI: подключён напрямую через OpenAI Platform (`OpenAI:BaseUrl=https://api.openai.com/v1`), модели без provider-prefix (`gpt-4o-mini` по умолчанию)
- [x] Удалена заглушка `ParseQuery` — фильтры настраиваются через чат
- [ ] Middleware ошибок (единый формат 500)
- [ ] Endpoint `POST /api/search/{id}/toggle-notifications`
- [ ] `IsUserPro(user)` хелпер + проверки в endpoints
- [ ] 44-ФЗ ea615 шаблон страницы (`EnrichFrom44_ea615` или универсализация селекторов)
- [ ] **Multi-customer tenders:** в ЕИС одна закупка может иметь несколько заказчиков (пример: карточка показывает "Несколько заказчиков" и отдельные блоки по каждому заказчику с ценой/ИКЗ/планом-графиком/местом поставки). Сейчас модель упрощает до `Tender.Customer` = один заказчик. Перед продакшн-масштабированием добавить `TenderCustomers[]`/`TenderCustomer` с ролями (`Customer`, `Organizer`, `AuthorizedBody`), долей начальной цены/обеспечений, ИКЗ, планом-графиком и местом поставки. Для обратной совместимости оставить основной `Tender.Customer`, но DeepAnalysis и Customer Analytics должны учитывать multi-customer, чтобы не приписывать всю сумму первому заказчику.
- [x] OpenAI models → config вместо константы: `OpenAI:FastScoringModel`, `OpenAI:ChatModel`, `OpenAI:PersonalScoreModel`, `OpenAI:DeepAnalysisModel`, `OpenAI:CustomerSummaryModel`. Можно перейти на GPT-5.x без правки кода и держать дорогую модель только на DeepAnalysis/CustomerSummary.
- [ ] **Промпт `DeepAnalyze` — финальная вычитка перед продакшн-масштабированием.** Часть проблем уже закрыта: агрегаты считаются в C# через `DeepAnalysisAggregator`, official metadata добавлены в user-message, промпт уточнён про конкуренцию/нацрежим/обеспечения. Исторический сигнал 14.05.2026: первые 4 анализа сходились к `OverallScore=75`; это стало причиной переноса формулы из GPT в код. Всё равно нужен прогон на ~20 реальных тендерах разных типов (мелкая поставка, крупная стройка, услуги, узкая ниша), сбор повторяющихся семантических косяков и точечная правка промпта до широкого запуска. После релиза любая правка промпта = переанализ тендеров = деньги.

### 🟡 Технический долг

- [ ] Email: `[RegularExpression]` (3 домена) → `[EmailAddress]`
- [ ] Name/Password regex ослабить (сейчас запрещены пробелы и кириллица)
- [ ] `AlertRepository.Add` — убрать SaveChanges из одиночного Add
- [ ] Хелпер "создать default профиль" (дублируется в Register, DeleteProfile, CreateProfile — один и тот же JSON-литерал пустых фильтров)
- [ ] Удалить неиспользуемые методы (`ITenderRepository.GetAll()`)
- [ ] Null-check ordering в `SearchProfileService.UpdateProfile`
- [ ] Hangfire `UsePostgreSqlStorage(string)` → новый overload
- [ ] HtmlParser таймзоны: учитывать `(МСК+N)` в `ParseDate`
- [ ] Семафор таймаут: `WaitAsync(TimeSpan.FromSeconds(30))`
- [ ] "Иной способ" 223-ФЗ тендеры приходят с ценой 0.00 — следует хранить null чтобы не путать с реальной нулевой ценой (ParsePrice возвращает 0 если RSS дал "0", лучше возвращать null если значение явно отсутствует)
- [ ] **🔥 СЛЕДУЮЩАЯ ЦЕЛЬ: Расширить HtmlParser — оставшиеся метаданные и шаблоны.** Уже сделано: ОКПД2/ОКВЭД, количество/цена за единицу/характеристики для 44-ФЗ, нацрежим, финансовое обеспечение, обеспечение заявки/контракта, гарантия, требования/преимущества, документы закупки. **Что ещё нужно парсить:** критерии оценки заявок, история изменений тендера, реестровый номер договора после заключения, больше 223-ФЗ-специфики, организация-заказчик как отдельный профиль, редкие шаблоны 44-ФЗ (`ea615`, `ok20`, `zk20`, `epo20`). Пройтись по реальным страницам 44-ФЗ и 223-ФЗ (сравнить мобильное приложение с сайтом — что показывает zakupki и не показывает приложение).
- [ ] **Расширить `DocumentTextExtractor` — старые форматы.** Сейчас поддержаны `.pdf`, `.docx`, `.xlsx`. Не поддержаны: `.doc`/`.xls` (старые бинарные форматы Office — нужен NPOI), `.odt`/`.ods` (OpenDocument — нужен AODL или подобное), `.rtf`. На MVP помечаем `Skipped`. Добавлять когда выявим что эти форматы реально встречаются на zakupki в значимой доле тендеров.
- [ ] **OCR для сканированных PDF.** Сейчас PDF без текстового слоя помечается `OcrNeeded=true` и пропускается. Часть тендеров (особенно старых заказчиков) выкладывает документы как сканы. Решения: (а) Tesseract в Docker-контейнере (+500MB на runtime, надо подбирать языки), (б) платный OCR-API (Yandex Vision, Azure Computer Vision). Стоимость OCR может быть значимой → добавить отдельный бюджет-гайд для OCR-вызовов.
- [ ] **HtmlParser: 44-ФЗ другие типы процедур.** `ExtractDocumentLinks` сейчас тестирован на `ea20` (электронный аукцион). Другие типы 44-ФЗ — `ea615`, `ok20` (открытый конкурс), `zk20` (запрос котировок), `epo20` (запрос предложений) — могут иметь другую вёрстку. Когда DeepAnalysisJob начнёт ловить тендеры этих типов и валиться на пустом списке документов — добавить ветки в `ExtractDocumentLinks44` под каждый шаблон.

### 📱 Flutter (мелкие задачи)

- [x] Flutter проект + зависимости (dio, go_router, flutter_secure_storage, url_launcher).
- [x] Feature-based структура `lib/features/{auth, tenders, saved, profiles, chat}/`.
- [x] `lib/core/api/api_client.dart` (dio + JWT interceptors).
- [ ] `firebase_messaging` подключение: зависимость добавлена, но нет полноценной инициализации Firebase, permission flow, регистрации FCM token на бэке и отправки push.
- [ ] Модель `Tender` с полем `source` (опц., готовность к мульти-источнику).
- [ ] `TenderCard` принимает `showSourceBadge: bool` (на MVP false).
- [ ] Тексты универсальные ("госзакупки и тендеры", не "zakupki.gov.ru").
- [ ] **UX: UI впереди бэкенда для фильтров/сортировки/профилей.** Сейчас часть действий ощущается как микроподвисание: пользователь открывает или применяет фильтры, а экран ждёт ответ API. Нужно перейти на optimistic UI / stale-while-revalidate: локально применяем выбранный фильтр/сортировку/профиль мгновенно, сразу перерисовываем список из уже загруженного кеша или локально отсортированной выборки, параллельно отправляем запрос на бэк, затем мягко заменяем данные реальным ответом. Ошибки показывать ненавязчиво и откатывать только состояние, которое бэк не принял. Кандидаты: быстрые сортировки, bottom sheet фильтров, переключение профиля, сохранение/снятие закладки, pull-to-refresh. Проверка: на медленной сети UI реагирует <100ms, нет blocking spinner на весь экран, повторный ответ бэка не сбрасывает выбранный фильтр.
- [x] `<queries>` в `AndroidManifest.xml` для url_launcher/Android package visibility.

### 💳 Оплата (этап 6) — базовая ЮKassa-интеграция

Базовый backend-слой оплаты. Поверх него потом строится дуальная модель из этапа 6.7.

- [ ] YuKassa `PaymentController` + webhook (один эндпоинт, обслуживает и in-app, и web-сценарий)
- [ ] Обновление `User.IsPro`/`ProExpiresAt` после оплаты
- [ ] Cron job на проверку истечения подписки
- [ ] Регистрация ИП на УСН 6% (необходимо для ЮKassa и рекуррентных платежей; самозанятый поддерживает только разовые подтверждаемые транзакции)

### 🌐 Бренд + социальный auth (этап 6.5 — отложено)

*Требует верификацию через Госуслуги для Yandex OAuth-приложения и покупки домена. Делается одним блоком, потому что всё взаимосвязано.*

**1. Покупка домена**
- [x] Купить домен — **`smarttenderai.ru` куплен** (reg.ru, ~199 ₽/год). `smarttender.ru` был занят, `.online` отбросили (плохой TLD для российского B2B).
- [x] Привязать NS-серверы к Cloudflare — DNS управляется через Cloudflare. **Named Tunnel настроен:** `dev.smarttenderai.ru` → локальный `localhost:5033` через `cloudflared`. Туннель `tenderai-dev` (UUID `bec22477-...`), конфиг в `~/.cloudflared/config.yml`, автозапуск через user-сервис `systemd --user`. Это убирает геморрой Quick Tunnel (менявшийся URL при каждом запуске) и даёт HTTPS из коробки. Production endpoint (`api.smarttenderai.ru`) пропишется когда поедем на VPS.
  - **⚠️ Известная проблема (17.05.2026):** с РФ-телефонов БЕЗ VPN запросы на `dev.smarttenderai.ru` иногда висят до timeout. Cloudflare использует QUIC/UDP, который у российских мобильных операторов фильтруется, fallback на TCP-TLS бывает медленным до 60+ секунд. Симптом: `DioException [receive timeout]`. Лечится включением любого VPN. На проде это уйдёт — российский VPS под `api.smarttenderai.ru` отвечает напрямую без Cloudflare. На dev — терпим, для тестирования с мобильника держать VPN включённым.
- [ ] Все upsell-услуги при покупке домена (платная почта, DomainSSL, переадресация, «электронное свидетельство», хостинг-пакеты) — **не брать**. Почта через Yandex 360, SSL через Let's Encrypt/Cloudflare, DNS-менеджмент через Cloudflare — всё бесплатно и лучше регистраторских поделок.

**2. Email-инфраструктура — два варианта на выбор**

*Бесплатный тариф Yandex 360 для бизнеса был отменён в 2024 — для нового домена либо платить за Yandex, либо использовать связку специализированных бесплатных сервисов. Решение зависит от того, нужен ли тебе полноценный почтовый клиент или достаточно автоматических уведомлений.*

**Вариант A — Yandex 360 для бизнеса (платно, всё в одном)**
- Тариф «Минимальный»: 319₽/мес за одного пользователя (~3800₽/год за ящик `noreply@smarttenderai.ru`)
- + Полноценный почтовый веб-клиент (можно читать и отвечать с почты домена)
- + Можно создать несколько ящиков (support@, admin@, sales@) и видеть все в одной панели
- + DKIM/SPF/DMARC настраиваются автоматически
- + Единая инфраструктура (отправка, приём, веб-клиент)
- − Платно даже для одного ящика
- − SMTP-лимит на отправку (~500/день) — на росте может стать узким местом
- Идеально если планируется регулярная переписка с юзерами и нужна полноценная почта.

Шаги внедрения (когда выберешь):
- [ ] Подключить домен к Yandex 360 → подтвердить владение TXT-записью через Cloudflare DNS
- [ ] Прописать MX, SPF, DKIM, DMARC записи (Yandex даст инструкцию)
- [ ] Создать ящик `noreply@smarttenderai.ru` (+опционально `support@`, `admin@`)
- [ ] Сгенерировать пароль приложения для SMTP
- [ ] Обновить user-secrets бэка: `Smtp:Username`/`Smtp:Password`/`Smtp:From` на новые значения. `Smtp:Host` остаётся `smtp.yandex.ru`

**Вариант B — Resend (отправка) + Cloudflare Email Routing (приём) — бесплатно**

*Resend — специализированный transactional email service. Аналоги: SendGrid (100/день free), Brevo (300/день free), Mailgun (3 месяца free).*
- Resend: 3 000 транзакционных писем/мес бесплатно. SMTP host `smtp.resend.com`, верификация домена через DKIM. Лучше доставляемость для писем-уведомлений, чем Yandex (Resend существует ровно для этого)
- Cloudflare Email Routing: бесплатный форвардинг `support@smarttenderai.ru` → твой Gmail
- + Полностью бесплатно
- + Превосходная доставляемость для транзакционных писем (Resend = SaaS-стандарт для startup'ов)
- + Не требует мейлбокса как такового — `SmtpEmailSender` просто меняет хост и креды
- + Можно перейти на API-вызовы вместо SMTP, если захочешь быструю отправку
- − Нет полноценного веб-клиента (отвечаешь на письма со своего Gmail)
- − Два сервиса вместо одного

Шаги внедрения (когда выберешь):
- [ ] Зарегистрироваться на resend.com → добавить домен `smarttenderai.ru` → получить DKIM-записи
- [ ] Прописать DKIM/SPF/DMARC записи в Cloudflare DNS → дождаться verified
- [ ] Создать API key (или SMTP-credentials)
- [ ] Обновить user-secrets бэка:
  - `Smtp:Host` → `smtp.resend.com`
  - `Smtp:Port` → `465`
  - `Smtp:Username` → `resend` (буквальная строка)
  - `Smtp:Password` → твой API token
  - `Smtp:From` → `noreply@smarttenderai.ru`
- [ ] Cloudflare → Email → Email Routing → Enable. Создать правило `support@smarttenderai.ru` → твой Gmail. CF сам пропишет MX-записи

**Что выбрать — решишь сам перед production-релизом.** Для MVP подойдёт любой. Yandex предпочтительнее если будешь активно отвечать пользователям, Resend+CF — если коммуникация на 95% автоматическая (коды, push-уведомления, billing).

- [ ] Перевыпустить Cloudflare Turnstile site (добавить production-домен в hostnames) — это нужно в обоих случаях

**3. Yandex OAuth (вход через Яндекс)**

*Принцип:* кнопка «Войти через Яндекс» на Login и Register. Generic OAuth2 Authorization Code flow поверх `flutter_inappwebview` (тот же пакет что для Turnstile). Нативного Flutter SDK у Яндекса нет — реализуем сами.

- [ ] **Регистрация приложения** на [oauth.yandex.ru](https://oauth.yandex.ru):
  - Платформа: Android-приложение
  - Redirect URI: `smarttender://oauth/yandex` (custom scheme)
  - Доступы: `login:email`, `login:info` (имя)
  - **Верификация через Госуслуги** — Яндекс требует подтвердить владельца домена/орг через ЕСИА, иначе scopes ограничены
  - Получить `Client ID` (фронт) и `Client Secret` (user-secrets бэка)

- [ ] **Бэкенд:**
  - Сущность `User`: добавить поля `ExternalProvider` (`'yandex'` / `'google'` / null), `ExternalId` (string?). Миграция.
  - Endpoint `POST /api/auth/yandex` принимает `{ code, codeVerifier? }`:
    1. Меняет code на access_token через `https://oauth.yandex.ru/token`
    2. Запрашивает userinfo через `https://login.yandex.ru/info?format=json`
    3. Находит юзера по email или (`ExternalProvider='yandex'`, `ExternalId=<yandex_uid>`) — или создаёт нового без пароля
    4. Возвращает JWT
  - Конфиг `Yandex:ClientId` / `Yandex:ClientSecret` в user-secrets

- [ ] **Фронтенд:**
  - Кнопка «Войти через Яндекс» на Login и Register с Я-логотипом (стилистика брендбука Яндекса)
  - При нажатии: `flutter_inappwebview` открывает `https://oauth.yandex.ru/authorize?response_type=code&client_id=...&redirect_uri=smarttender://oauth/yandex`
  - Перехват редиректа на `smarttender://oauth/yandex?code=...` через `shouldOverrideUrlLoading`
  - Закрыть WebView, отправить code на бэк, получить JWT, сохранить
  - Custom scheme в `AndroidManifest.xml`:
    ```xml
    <intent-filter>
      <action android:name="android.intent.action.VIEW" />
      <category android:name="android.intent.category.DEFAULT" />
      <category android:name="android.intent.category.BROWSABLE" />
      <data android:scheme="smarttender" android:host="oauth" />
    </intent-filter>
    ```

**4. Apple Sign In — отложено до выхода в App Store**

Нужен Apple Developer Program ($99/год, оплата с российских карт сейчас невозможна). Сейчас не делаем — только когда:
- (а) Бэк на VPS работает
- (б) Android-версия в Google Play / RuStore набрала первых юзеров
- (в) Решён вопрос с Apple Developer Program (через посредника / зарубежное юр.лицо)

Когда дойдёт — встраивание Sign In with Apple займёт 2-3 часа, использует те же поля `ExternalProvider='apple'`/`ExternalId` что и Yandex OAuth.

**5. Google OAuth — не делаем на MVP**

Требует Google Play Services на устройстве, что у части российской аудитории (Huawei, прошивки без GMS) недоступно. Yandex покрывает то же самое и не имеет этой проблемы. Можно вернуться, если будет реальный спрос.

### 💸 Дуальная модель оплаты + два билда (этап 6.7 — отложено)

*Принцип:* Apple App Store и Google Play по своим guidelines требуют **обязательно** использовать IAP / Play Billing (комиссия 15-30%) для продажи цифровых подписок ВНУТРИ приложения. Anti-steering rule: внутри приложения **нельзя даже показывать цену** Pro или ставить кнопку «Купить здесь». RuStore таких ограничений не накладывает (ФАС обязала). Решение: один кодовый репозиторий, два билда с разной payment-логикой через `--dart-define`.

**Стратегия (Netflix-style для зарубежных магазинов):**

| Билд | Магазин | Способ оплаты | Что видит юзер в Paywall |
|---|---|---|---|
| `STORE=rustore` | RuStore | ЮKassa **внутри приложения** | Кнопка «Оформить Pro 699₽», открывает WebView с ЮKassa |
| `STORE=external` | App Store + Google Play | ЮKassa **на сайте `smarttenderai.ru`** | Текст «Pro доступен на smarttenderai.ru», без цены и без CTA-кнопок |

После оплаты на сайте — бэк обновляет `User.IsPro`, юзер при следующем заходе в приложение видит активный Pro. Без in-app транзакции, без anti-steering риска.

**Реализация в Flutter:**

- [ ] `lib/core/config/build_config.dart`:
  ```dart
  const String kStore = String.fromEnvironment('STORE', defaultValue: 'rustore');
  bool get isInAppPayment => kStore == 'rustore';
  ```
- [ ] Build-скрипты:
  ```bash
  flutter build apk --dart-define=STORE=rustore     # для RuStore
  flutter build appbundle --dart-define=STORE=external  # для Google Play
  flutter build ipa --dart-define=STORE=external         # для App Store
  ```
- [ ] `PaywallScreen` ветвится по `isInAppPayment`:
  - `true`: открывает in-app payment screen (WebView с ЮKassa)
  - `false`: `url_launcher.launch('https://smarttenderai.ru/checkout?token=$jwt')` — внешний браузер
- [ ] Deep link `smarttender://payment-success` для возврата после оплаты на сайте (показать «Pro активирован»)

**Реализация на бэке (одна логика для всех):**

- [ ] Endpoint `POST /api/payment/create-yukassa` — создаёт платёж в ЮKassa, возвращает confirmation URL
- [ ] Webhook `POST /api/payment/yukassa-callback` — ЮKassa дёргает после успешной оплаты, бэк проверяет подпись, ставит `IsPro=true`, `ProExpiresAt=now+1month`
- [ ] Endpoint `GET /api/payment/status` — клиент опрашивает статус подписки (для UI)

**Реализация сайта `smarttenderai.ru` (минимум 4 страницы):**

- [ ] **Лендинг** (`/`) — описание продукта, скриншоты, кнопки скачать в RuStore/Google Play/App Store. Нужен и для маркетинга, и для review-команд магазинов (они смотрят, есть ли у тебя сайт-визитка)
- [ ] **Checkout** (`/checkout`) — принимает JWT юзера в URL-параметре, показывает «Pro 699₽/мес», кнопка оплаты → редирект на ЮKassa. После успеха — редирект на `/payment/success` с deep-link обратно в приложение
- [ ] **Privacy Policy** (`/privacy`) — обязательно для RuStore, Google Play, App Store. Кто собирает данные, какие, зачем, как удалить
- [ ] **Terms of Service** (`/terms`) — обязательно для приёма платежей в РФ + по требованию магазинов

**Стек для сайта (рекомендация):** Vercel + Next.js. Бесплатно (free tier), deploy push-to-git, SSR из коробки, идеально для лендинга + checkout. Если из РФ тупит — через Cloudflare нормально. После выхода на серьёзную выручку — можно переехать на VPS рядом с бэком.

**Когда делать:**

Не сейчас. Сначала RuStore-релиз (in-app ЮKassa достаточно), первые платящие юзеры, потом — когда поедешь в Казахстан получать карту → откроешь Google Play Developer Console → начнётся подготовка ко второму магазину → тогда и пишем сайт + `STORE=external` билд.

**Подводный камень: Apple жёстче Google.** App Store review может зарубить даже мягкое «Pro доступен на сайте» если усмотрят anti-steering. Безопаснее — вообще ничего про подписку не упоминать в iOS-билде, только в Settings → «Вход в аккаунт» (если Pro — фичи открыты, если нет — режим Free без напоминаний). Netflix именно так делает.

### 🚀 Деплой (этап 7) — Russian VPS

**Почему не Railway/Vercel/AWS:** zakupki.gov.ru блокирует исходящий трафик из иностранных дата-центров (геоблок). RSS-парсер с Railway US-West вечно таймаутит на `https://zakupki.gov.ru/...`. Единственный путь — хостить бэк физически в РФ.

**Тестовый деплой на Railway** (осень 2025) подтвердил эту проблему: миграции применились, бэк запустился, БД работала, но `Parser.Parsing()` падал с `TaskCanceledException` (timeout 30s) на каждом cron-тике. Проект на Railway оставлен для опытных целей, **production-инфраструктура должна быть в РФ**.

**Где смотреть:**
- **Selectel** — гибкий VPS, Postgres-as-a-Service. ~500-1000 руб/мес для MVP.
- **Yandex Cloud** — Compute Cloud + Managed PostgreSQL, заметно дороже но scalable.
- **TimeWeb Cloud / Beget** — простые и дешёвые VPS, ~300-500 руб/мес для старта.

**Чек-лист деплоя:**
- [ ] Завести VPS (Ubuntu 22.04+) + Managed PostgreSQL (или Postgres в контейнере на том же VPS)
- [ ] Установить .NET runtime 10.0 (или развернуть через Docker)
- [ ] systemd-юнит для автостарта `dotnet TenderAI.API.dll`
- [ ] Nginx как reverse proxy с SSL (Let's Encrypt через certbot)
- [ ] env-переменные через `/etc/systemd/system/tenderai.service` Environment= или `.env` файл с правами 600
  - `Jwt__Key`, `Jwt__Issuer`, `OpenAI__ApiKey`, `ConnectionStrings__DefaultConnection`
- [ ] Открыть порт 443/80 в файрволе, закрыть остальные
- [ ] Применить миграции: `dotnet TenderAI.API.dll` запустит `db.Database.Migrate()` сам (если оставить вызов в Program.cs)
- [ ] Закрыть `/hangfire` авторизацией перед запуском
- [ ] Хранить логи (journalctl или file rotation)

**⚠️ Split tunneling для девелопмента:**

Когда работаешь локально + Outline VPN, нужно роутить локальные подсети напрямую (не через VPN), иначе телефон не достучится до dev-бэка по WiFi:
```bash
sudo ip route add 10.106.180.0/24 dev wlp46s0 table 233
```
(подставить свою подсеть и интерфейс)

То же самое если через split-tunnel ходишь на специфические IP — для каждого добавить роут.

**OpenAI Platform:** прямой API может зависеть от сетевой доступности с выбранного VPS/региона. Если РФ-VPS не ходит напрямую в OpenAI, понадобится сетевой прокси/VPN на уровне backend или альтернативный регион деплоя.

**Firebase / Google Play:** Доступ к Google-сервисам с РФ-VPS возможен через прокси/VPN на уровне приложения. Альтернатива push — собственный сервер push'ей через WebSocket (но это лишняя работа на старте, лучше Firebase + прокси).

### 📦 Дистрибуция APK

- [ ] Google Play Console (одноразовый взнос $25, 7 дней review)
- [ ] RuStore (бесплатно, важно для российского рынка после потенциального ухода Google Play)
- [ ] Подпись APK: production keystore, бэкапить в безопасное место
- [ ] Versioning (semver в `pubspec.yaml`, build numbers в Android Studio gradle)
