# TenderAI

Мобильное приложение (Flutter) для участников госзакупок РФ. Юзер описывает что ищет → GPT парсит в фильтры → бэк мониторит `zakupki.gov.ru` → push-уведомления + AI-оценка.

**Аудитория:** ИП/малые ООО без тендерного отдела. Не для крупняка (у них Контур).
**MVP scope:** 44-ФЗ + 223-ФЗ через `zakupki.gov.ru`. Коммерческие площадки — после релиза.
**Pro:** 699 руб/мес.

---

## Ключевые архитектурные решения

**Гибридный двухступенчатый парсинг.** `RssParser` сразу извлекает из RSS-description базовые поля (Title, Stage, TenderType, Customer.Organization, ContractPrice.StartPrice, Currency) — этого достаточно для отображения тендера в ленте и AI-скоринга. `HtmlParser` (HtmlAgilityPack) запускается фоновым `HtmlParseJob` и **догоняет детальные поля** (Email, Phone, PostalAddress, Location, ResponsiblePerson, TenderProcedure-даты, Region/RegionCode) когда zakupki публикует детальную HTML-страницу. Ключевые особенности:
- HTML-страница свежего тендера может быть **недоступна часами** после публикации в RSS — это нормально. Job ретраит каждые 5 минут.
- Через 2 дня по PublishedAt — сдаёмся (`PublishedAt > now - 2d` в query).
- В `HtmlParser.EnrichFrom*` каждое поле через `??=` — RSS-данные **не перезаписываются** null'ами.
- В `HtmlParser` early return при `sections.Count == 0` — если страница пустая ("Информация не найдена"), ничего не трогаем.
- 223-ФЗ и 44-ФЗ имеют **разные шаблоны** страниц → две ветки: `EnrichFrom44` (`section__info`/`blockInfo__section`), `EnrichFrom223` (`common-text__title`/`common-text__value`/`registry-entry__*`/`price-block__*`). Роутинг по `tender.LawType`, который проставляется в `RssParser` по подстроке `/223/` в URL.
- 44-ФЗ ea615 (`/epz/order/notice/ea615/...`) парсится частично — другая вёрстка. Точечно дописать после MVP.

**Owned Entities.** `Customer`, `TenderProcedure`, `ContractPrice` хранятся в той же таблице `Tenders` через `OwnsOne`. Один SELECT тянет всё, нет JOIN'ов. EF считает owned entity == null, если все его поля null → запрос `Where(t => t.Customer == null)` работает как "не парсили HTML".

**IQueryable + пагинация.** `TenderService.GetTendersForUser(userId, profileId, page, pageSize)` → `PagedResult<Tender>`. profileId обязателен, IDOR-защита через `GetByIdForUser`. `ApplyFilters` — static, добавляет `Where` условно. Фильтрация и пагинация на уровне SQL.

**Singleton OpenAIClient + Semaphore(20).** Один клиент на всё приложение. Все вызовы к OpenAI обёрнуты глобальным семафором — макс 20 параллельных, остальные ждут.

**Чат stateless.** История на клиенте (`flutter_secure_storage`), бэк не хранит. Каждый запрос фронт шлёт `{message, history[]}`. Бэк добавляет свой system prompt + history (берёт `TakeLast(20)`, игнорирует `system` от клиента — защита от prompt injection).

**Динамический профиль через чат.** `SearchProfile` — живой стейт, который меняет либо юзер вручную, либо GPT по итогам чата. Каждый чат-ход — GPT возвращает JSON `{reply, action, newFilters?}`. Если `action == updateFilters` → бэк перезаписывает `ParsedParams` (полная замена, без частичных слияний). Если `action == answer` → профиль не трогаем. Кнопки "Применить к профилю" нет — всё происходит автоматически.

**Универсальный vs персональный скоринг.**
- `TenderScore` (per-tender, persisted): `Profitability` (int 0-100), `Competition` (int 0-100), `Description`. Считает `ScoringJob` один раз. Используется как фильтр (`MinProfitability`).
- `PersonalTenderScore` (per-profile, persisted с ротацией): `WinChance` (int 0-100), `Reasoning`. Считается батчем на каждом ходу чата для топ-20 видимых тендеров. На каждом ходу — `DELETE WHERE ProfileId=X` + INSERT новых. Не используется как фильтр (для MVP).

**Готовность к мульти-источнику** (НЕ сделано). Архитектура поддерживает. Минимальная подготовка когда понадобится: добавить `Tender.Source`, `ParsedSearchParams.Sources`, составной уникальный индекс `(Source, ExternalId)`, отдельные папки `ExternalServices/Zakupki/`, `ExternalServices/B2BCenter/`.

---

## Стек

**Бэкенд:** ASP.NET Core (.NET 10), PostgreSQL + EF Core (с OwnsOne), Hangfire, OpenAI SDK через **proxyapi.ru** (модель `openai/gpt-4o-mini`, base URL `https://openai.api.proxyapi.ru/v1`), HtmlAgilityPack.
**Фронтенд:** Flutter, flutter_bloc, dio, go_router, flutter_secure_storage, firebase_messaging, url_launcher.
**Секреты:** `dotnet user-secrets` для локалки (`Jwt:Key`, `OpenAI:ApiKey`, `ConnectionStrings:DefaultConnection`). На проде — env-переменные.
**Деплой (НЕ сделано):** Российский VPS (Selectel / Yandex Cloud / TimeWeb / Beget) для бэка + Postgres, Firebase для push, Google Play + RuStore, ЮKassa. **Не Railway** — см. ниже про zakupki.gov.ru.

---

## Структура проекта

```
SmartTender/
  TenderAI.API/                           ← http://localhost:5033
    Program.cs                            ← DI, JWT, Hangfire, RateLimiter, OpenAIClient singleton
    Controllers/
      AuthController.cs                   ← /api/auth/register, /login
      SearchController.cs                 ← /api/search/Create (создаёт профиль с пустыми фильтрами,
                                            настройка через чат), GetProfiles, PUT/DELETE {id:guid}
      TenderController.cs                 ← /api/tenders/TendersFeed (PagedResult), /{id}
      NotificationController.cs           ← /api/notifications/toggle (мастер-свитч на User)
      GptController.cs                    ← /api/gpt/chat/{profileId} — оркестрация:
                                            ChatReply → save profile → top-20 тендеров → ScorePersonalBatch для Pro
      SavedController.cs                  ← /api/storage/Save/{id:guid}, DELETE {id:guid}, GetSaved

  TenderAI.Core/
    Constants/
      RegionMap.cs                        ← static. NameToCode dict (85+ регионов РФ), GetCode()
    Entities/
      User.cs                             ← + DailyChatCount, ChatCountResetAt, IsPro, ProExpiresAt, NotificationsEnabled
      Tender.cs                           ← Id, ExternalId, Title, TenderType, RegionCode, Url, LawType, Stage,
                                            PublishedAt, UpdatedAt, nav: Customer, TenderProcedure, ContractPrice, TenderScore
      Customer.cs                         ← OWNED. Organization, PostalAddress, Location, ResponsiblePerson,
                                            Email, PhoneNumber, AdditionalInformation, Region, Inn, Ogrn, Kpp
      TenderProcedure.cs                  ← OWNED. ApplicationStartAt, ApplicationDeadline, ProposalDate, DeterminingSupplierTime
      ContractPrice.cs                    ← OWNED. StartPrice (decimal?), Currency, IKZ
      SearchProfile.cs                    ← + Name, NotificationsEnabled (per-profile)
      TenderScore.cs                      ← Profitability (int 0-100), Competition (int 0-100), Description. UNIVERSAL.
      PersonalTenderScore.cs              ← Id, ProfileId (FK), TenderId (FK), WinChance (int 0-100), Reasoning, CreatedAt.
                                            PER-PROFILE. Уникальный индекс (ProfileId, TenderId), каскад от SearchProfile/Tender.
      Alert, Payment, SavedTender         ← стандартные
    DTOs/
      AuthResult, RegisterRequest (с DataAnnotations), LoginRequest, UserDTO,
      SearchProfileDTO, UpdateSearchProfileDTO,
      ParsedSearchParams                  ← Keywords, RegionCodes, Stage, LawType, MinProfitability (int? 0-100),
                                            PriceFrom, PriceTo (на будущее — Sources, MaxCompetition)
      PagedResult<T>                      ← Items, Page, PageSize, Total
      ChatMessageDTO                      ← Role ("user"/"assistant"), Content
      ChatRequestDTO                      ← Message [Required, MaxLength(250)], History[]
      ChatHistoryDTO                      ← History[]
    Interfaces/
      IUserRepository                     ← Add, GetByEmail, GetById, Update, UpdateNotifications, GetUsersWithNotifications
      ISearchRepository                   ← Add, GetByUserId, GetByIdForUser (IDOR), Delete(id, userId), Update
      ITenderRepository                   ← GetById, Query() → IQueryable<Tender>
      IAlertRepository, IScoreRepository
      ISavedRepository                    ← AddTender, Delete(userId, tenderId), GetByUserId, Exists
      IPersonalScoreRepository (TODO)     ← ReplaceForProfile(profileId, scores), GetByProfileAndTender, GetByProfile
    Services/
      AuthService                         ← Register (создаёт default "Все тендеры" профиль), Login. JWT 7 дней (костыль)
      SearchProfileService                ← CRUD + auto-recreate default при удалении последнего.
                                            CreateProfile создаёт с пустыми фильтрами, настройка через чат.
      TenderService                       ← GetTendersForUser → PagedResult. ApplyFilters static
                                            (Keywords, LawType, Stage, RegionCodes, MinProfitability >=, PriceFrom/To).
      GptService                          ← ScoreTender (числа 0-100, JsonObject ResponseFormat),
                                            ChatReply (структурный JSON {reply, action, newFilters}),
                                            ScorePersonalBatch (батч-оценка топ-20 для Pro). SemaphoreSlim(20).
                                            BuildChatSystemPrompt, BuildPersonalScoreSystemPrompt(profile).
                                            Инжектит OpenAIClient (singleton, base URL proxyapi.ru).
                                            CHAT_MODEL = "openai/gpt-4o-mini" (формат proxyapi).
      SavedService                        ← Add (с Exists check), Delete, GetByUserId

  TenderAI.Infrastructure/
    Database/
      AppDbContext.cs                     ← OwnsOne (Customer, TenderProcedure, ContractPrice).
                                            Unique index ExternalId. FK indexes (Alert, SavedTender, SearchProfile, TenderScore).
                                            Unique composite index PersonalTenderScores (ProfileId, TenderId).
                                            Cascade User → SearchProfile, SearchProfile → PersonalTenderScore,
                                            Tender → PersonalTenderScore.
    Migrations/                            ← много миграций включая RestructureTenderWithOwnedEntities, AddSavedTenders,
                                              AddChatLimitAndProFields, ConfigureRelationshipsAndIndexes,
                                              AddPersonalScoreAndProfitabilityToInt, ...
    Repositories/                          ← реализации интерфейсов
    ExternalServices/
      RssParser.cs                        ← class Parser. Реальный HTTP к
                                            https://zakupki.gov.ru/epz/order/extendedsearch/rss.html?recordsPerPage=_500.
                                            Извлекает из <description> через regex: Title, Stage, TenderType,
                                            Customer.Organization, ContractPrice.StartPrice, Currency.
                                            LawType определяет по `/223/` в URL. Дедуп через HashSet (один SQL).
                                            Хелперы Extract(label), ParsePrice (с HtmlEntity.DeEntitize).
                                            Зарегистрирован через AddHttpClient<Parser> с UA и timeout 30s.
      HtmlParser.cs                       ← EnrichTender(Tender, html) — публичный роутер по tender.LawType.
                                            EnrichFrom44 / EnrichFrom223 — приватные ветки с разными селекторами.
                                            Все присваивания через ??= (не перезатирают RSS-данные).
                                            Early return при пустом sections.
                                            ExtractSections44 (`section__info`/`blockInfo__section`),
                                            ExtractSections223 (`common-text__title/value`).
                                            Хелперы ParseDecimal (с HtmlEntity.DeEntitize для `&#8381;`), ParseDate.
                                            Использует RegionMap.GetCode().
    Jobs/
      HtmlParseJob                        ← Query: Customer.Email == null AND Customer.Organization != null
                                            AND PublishedAt > now-2d. Take(30), HTTP GET, EnrichTender,
                                            500мс delay между запросами, [DisableConcurrentExecution].
                                            Зарегистрирован через AddHttpClient<>.
      ScoringJob                          ← Query: Title != null AND !TenderScores.Any.
                                            (Title != null — гарантия что RSS уже отработал, иначе
                                            GPT получит пустой Title и поставит 0/0 "недостаточно данных").
                                            Take(50), OpenAI ScoreTender (числа 0-100), batch SaveChanges,
                                            [DisableConcurrentExecution]. UNIVERSAL only —
                                            персональный скоринг считается per-chat-turn, не job'ом.
      NotificationJob                     ← Активные профили + alerts в HashSet, ApplyFilters per-profile,
                                            batch newAlerts → SaveChanges
```

**Hangfire recurring jobs** (Program.cs):
- `rss-parser` — */3 мин
- `notifications` — */5 мин
- `scoring` — */10 мин
- `html-parse` — */5 мин (плюс enqueue из RssParser)

---

## Что работает (Postman-протестировано на живых данных)

**Auth:** `POST /send-code` (двухэтапная регистрация: email-код через Yandex SMTP `SmartTenderAI@yandex.com`, BCrypt-хэш кода в БД, TTL 5 мин, 5 попыток, cooldown 60 сек, Cloudflare Turnstile на эндпоинте), `POST /register` (требует `code`, создаёт default profile, возвращает JWT 7 дней), `POST /login`. Hangfire job `email-code-cleanup` каждые 10 мин чистит просроченные.
**Search profiles:** `POST /Create` (создаёт с пустыми фильтрами — настраивается через чат), `GET /GetProfiles`, `PUT /{id}`, `DELETE /{id}` (auto-recreate "Все тендеры").
**Tenders:** `GET /TendersFeed?profileId=&page=&pageSize=` → `PagedResult<Tender>`. `GET /{id}`.
**Notifications:** `POST /toggle` (мастер-свитч).
**GPT chat:** `POST /chat/{profileId}` — оркестрация: ChatReply → save profile → top-20 тендеров → персональный скор для Pro → `ChatActionResult` (rate-limit 5/мин, Free 3/день). **Протестировано вживую через proxyapi.ru** — GPT корректно различает `action=answer` (просто отвечает, спрашивает уточнения) и `action=updateFilters` (обновляет ParsedParams). На примере "Покажи тендеры на ремонт зданий в Москве до 5 миллионов" → `keywords=["ремонт зданий"], regionCodes=["77"], priceTo=5000000`.
**Saved:** `POST /Save/{id}`, `DELETE /{id}`, `GET /GetSaved` (с Include Tender).
**RSS pipeline:** `RssParser` тащит реальные данные с zakupki.gov.ru (раз в 3 минуты), сразу заполняет основные поля. `HtmlParseJob` догоняет детали (Email, телефон, адрес, даты) когда детальная страница тендера становится доступна.
**Универсальный AI-скоринг:** `ScoringJob` оценивает тендеры через `gpt-4o-mini`. Стоимость ~0.027 коп / тендер. Оценки разнообразные (Profitability 30-80, Competition 10-80), описания осмысленные.
**Hangfire dashboard:** `/hangfire` (TODO: закрыть авторизацией).

---

## Что НЕ реализовано

**Бэкенд:**
- Middleware для ошибок (единый формат 500)
- Refresh tokens / logout / revoke (JWT 7 дней — костыль)
- reCAPTCHA на /register
- Rate limit на /login (политика `"auth"` зарегистрирована, но не привязана)
- ForwardedHeaders middleware (для реального IP за прокси)
- Endpoint `POST /api/search/{id}/toggle-notifications` (per-profile)
- Free/Pro проверки в endpoints (поля есть, логика не везде)
- 44-ФЗ ea615 шаблон (`/epz/order/notice/ea615/...`) парсится частично — нужна отдельная ветка в HtmlParser
- ЮKassa, Firebase push

**Фронтенд:**
- Готово: TendersScreen с пагинацией и фильтрами, TenderScreen, TenderCard, SavedTendersScreen, swipe-to-save через Dismissible, AppBar bookmark-кнопка.
- Не начат: **ChatScreen (главный экран чата с GPT — следующая большая задача)**, OnboardingScreen, SettingsScreen, PaywallScreen, SearchProfilesScreen (CRUD профилей).
- Auth (Login/Register) — частично, статус не финальный, нужно проверить.
- Финальный дизайн (цвета, шрифты, тёмная тема) — не делали.

---

## Технические заметки

- .NET 10, PostgreSQL `tenderai`, JWT BCrypt 7 дней
- DI: `OpenAIClient` — Singleton (с base URL proxyapi.ru через `OpenAIClientOptions.Endpoint`); `HtmlParseJob` и `Parser` через `AddHttpClient<>`; всё остальное — Scoped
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
| Чат с GPT | 3/день | без ограничений |
| История | 7 дней | 90 дней |
| Регионов | 1 | Все |
| Площадки (после релиза) | только госзакупки | + коммерческие |

---

## TODO

### 🎯 Глобальный план до релиза

1. **Динамический профиль через чат + персональный скоринг для Pro**

   *Принцип:* юзер пишет в чате → GPT решает (a) обновить фильтры профиля, (b) ничего не трогать. Полная замена фильтров (без частичных слияний). Персональный скор для Pro — считается батчем для топ-20 видимых тендеров на каждом чат-ходу, перезаписывается полностью.

   ✅ Бэк (Этапы 1-4) **протестирован вживую через proxyapi.ru** — `POST /api/gpt/chat/{profileId}` корректно различает `answer` и `updateFilters`, GPT возвращает структурный JSON, оркестрация в endpoint работает.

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
     - [x] `GptService.ScorePersonalBatch`: один батч-вызов GPT, JSON-обёртка `{scores: [...]}`, до 20 саммари тендеров (Title, Price, Customer, Region, Stage, Deadline).
     - [x] `BuildPersonalScoreSystemPrompt` со шкалой WinChance.
     - [x] DI регистрация в `Program.cs`.

   - [x] **Этап 4 — оркестрация в endpoint /chat**
     - [x] `POST /api/gpt/chat/{profileId}` оркестрирует: ChatReply → save profile → GetTendersForUser top-20 → для Pro `ScorePersonalBatch` + `ReplaceForProfile` → возврат полного `ChatActionResult`.
     - [x] Удалены `/apply` endpoint, `ApplyChatToProfile`, `BuildApplySystemPrompt`, `ChatHistoryDTO`.
     - [x] Free vs Pro: `Scores = null` для Free.

   - [ ] **Этап 5 — фронт-интеграция Flutter** (см. ниже отдельным блоком)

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
   - [ ] **ChatScreen** (основной): UI чата, история в `flutter_secure_storage`, отправка `POST /api/gpt/chat/{profileId}` с `{message, history}`. Парсинг `ChatActionResult`: если `profileUpdated` → обновить ленту в global state; показать `tenders[]` + сопоставить со `scores[]` через Map<tenderId, PersonalScore>.
   - [ ] **LoginScreen / RegisterScreen** — проверить что есть, доделать что нет.
   - [ ] **OnboardingScreen** — первый запуск, объяснение приложения.
   - [ ] **SearchProfilesScreen** — CRUD профилей (создать/удалить, выбрать активный).
   - [ ] **SettingsScreen** — глобальный toggle уведомлений + per-profile toggle.
   - [ ] **PaywallScreen** — окно оплаты Pro подписки (после YuKassa).
   - [ ] Полировка дизайна: цвета, шрифты, отступы, светлая/тёмная тема.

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

6. **🔬 Глубокий анализ тендеров — Pro-фича (Вариант Б — проактивный)**

   *Идея:* каждый новый тендер автоматически проходит deep-analysis сразу после попадания в базу. Pro-юзер на детальной карточке моментально видит готовый AI-разбор: краткое summary, тех. требования, риски и красные флаги, рекомендация участвовать/пропустить. Без ожидания, без очередей.

   **Сравнение подходов (зафиксировано):**

   | Параметр | Вариант А (on-demand) | **Вариант Б (proactive) — выбран** |
   |---|---|---|
   | Когда анализируется | Когда первый юзер открыл вкладку «Глубокий анализ» | Сразу после RSS-парсинга нового тендера |
   | UX | 30-60 сек ожидание у первого юзера | Моментально для всех Pro-юзеров |
   | Стоимость токенов | Минимум — анализируем только то, что смотрят | **Высокая — анализируем всё, что прилетает** |
   | Хранилище | Только проанализированные | Тоже только результат (файлы удаляются после) |
   | Реализация | Сложнее (queue, status-poll, cache-invalidation) | Проще (один линейный pipeline) |

   **💰 Экономика (реальные цифры).** Фактический темп RSS — ~5-6 тендеров/час, т.е. **120-150 тендеров/сутки**. С добавлением других площадок (B2B-Center, etc.) — максимум ~800/сутки. При gpt-4o-mini и среднем deep-analysis на 50k input + 1k output токенов: **~$6-7/день ≈ 5-6 тыс ₽/мес** на анализ всех новых тендеров. Это дешевле одного Pro-подписчика. **Бюджетной катастрофы нет**, pre-filter по Profitability становится опциональным (можно анализировать всё). Cost guards (этап 6) всё равно оставляем как защитный пояс от багов (зацикленный retry, аномальный тендер на 500к токенов), но это уже не блокер.

   ---

   ### Пошаговый план реализации (Вариант Б)

   **Этап 1 — Сущности и хранилище (~2 часа)**
   - [ ] `TenderAttachment` сущность: `Id (Guid), TenderId (FK), FileName, OriginalUrl, S3Key, FileHash (SHA-256), FileSize, ContentType, DownloadedAt`. Hangfire создаёт записи при скачивании, удаляет после анализа (или хранит N дней по флагу).
   - [ ] `DeepAnalysis` сущность: `Id, TenderId (FK, unique), Summary, TechnicalRequirements (JSON-массив), Deadlines (JSON), Risks (JSON-массив), Recommendation (enum: participate/skip/review), Confidence (int 0-100), TokensUsed, ModelUsed, AnalyzedAt, AttachmentsFingerprint (string SHA-256 от объединённых хэшей файлов)`.
   - [ ] Миграция: индексы `TenderId` unique на `DeepAnalysis`, FK на `TenderAttachment`, каскад от `Tender` → `DeepAnalysis`/`TenderAttachment`.
   - [ ] S3-совместимое хранилище: **Yandex Object Storage** или **Selectel S3**. Подключение через `AWSSDK.S3` (поддерживает S3-совместимые endpoint). Bucket `tenderai-attachments`. Конфиг в user-secrets: `S3:Endpoint`, `S3:AccessKey`, `S3:SecretKey`, `S3:Bucket`.
   - [ ] Сервис `IAttachmentStorage` с методами `UploadAsync(Stream, key)`, `DownloadAsync(key)`, `DeleteAsync(key)`, `ExistsAsync(key)`. Реализация `S3AttachmentStorage`.

   **Этап 2 — HtmlParser: извлечение ссылок на документы (~3 часа)**
   - [ ] Метод `ExtractDocumentLinks(string html, string lawType)` → `List<DocumentLink>` (`Url`, `FileName`, `ContentType?`).
   - [ ] Для **44-ФЗ**: на детальной странице тендера ссылка на вкладку «Документы» (обычно `/epz/order/notice/printForm/...documents.html` или JSON-эндпоинт). Парсинг блока `attachment-name`/`file-download-link`.
   - [ ] Для **223-ФЗ**: своя вёрстка (`common-text__title="Документация"` → ссылки). Тестировать на 5-10 реальных тендерах обоих типов.
   - [ ] Лимиты: пропускаем тендеры где документов > 20 файлов или общий размер > 50 MB (метаданные HEAD-запросом).

   **Этап 3 — Document download + text extraction (~4 часа)**
   - [ ] `DocumentDownloader` сервис: отдельный `HttpClient` (User-Agent другой, чем у RssParser, чтоб не палиться). Стриминговое скачивание → S3 без буферизации всего в памяти. SHA-256 считается на лету.
   - [ ] Text extraction:
     - PDF: библиотека **PdfPig** (бесплатная, .NET native, MIT). Извлекает текст постранично. Лимит: 100 страниц per файл.
     - DOCX: **DocumentFormat.OpenXml** (Microsoft, бесплатная). Текст из всех параграфов.
     - Сканированные PDF (нет текстового слоя): помечаем флагом `OcrNeeded=true`, пока **пропускаем** (OCR через Tesseract — отдельная задача после MVP, требует +500MB на runtime).
   - [ ] Лимит: 200 000 символов суммарного текста с одного тендера (~50 000 токенов). Если больше — обрезаем (приоритет: ТЗ, требования, контракт).
   - [ ] Расчёт `AttachmentsFingerprint` как `SHA256(file1Hash || file2Hash || ...)`, по которому потом инвалидация.

   **Этап 4 — GPT deep analysis (~3 часа)**
   - [ ] `GptService.DeepAnalyze(tender, documentsText)` → `DeepAnalysisDTO`. Новый метод рядом со `ScoreTender`.
   - [ ] System prompt инструктирует вернуть JSON со схемой:
     ```json
     {
       "summary": "2-3 предложения о сути тендера",
       "technicalRequirements": ["требование 1", "требование 2", ...],
       "deadlines": {"applicationDeadline": "...", "executionPeriod": "..."},
       "risks": ["риск 1", "риск 2", ...],
       "recommendation": "participate" | "skip" | "review",
       "confidence": 0-100
     }
     ```
   - [ ] Модель: `gpt-4o-mini` на старте (~$0.15/1M input, $0.60/1M output). При тестах оценить качество. Если плохо — поднять до `gpt-4o` (~$2.50/$10) для Pro+ тарифа в будущем.
   - [ ] `ResponseFormat = JsonObject`, `temperature = 0.3` для консистентности.
   - [ ] Семафор тот же что у `ScoreTender` (max 20 одновременных запросов к OpenAI).

   **Этап 5 — Hangfire job: DeepAnalysisJob (~3 часа)**
   - [ ] Создаётся при появлении нового тендера в `RssParser.SaveNewTenders` → `BackgroundJob.Enqueue<DeepAnalysisJob>(j => j.Run(tenderId))`. Не recurring — по событию.
   - [ ] Алгоритм:
     1. Загрузить тендер + HTML детальной страницы (если уже скачан HtmlParseJob'ом — взять из БД, иначе подождать)
     2. `ExtractDocumentLinks` → список URL
     3. Если документов нет → создать `DeepAnalysis` со статусом «недостаточно данных», выйти
     4. Скачать каждый файл → S3 → создать `TenderAttachment` записи
     5. Извлечь текст из каждого → склеить → обрезать до лимита
     6. `GptService.DeepAnalyze(tender, text)` → `DeepAnalysisDTO`
     7. Сохранить `DeepAnalysis` в БД с `AttachmentsFingerprint`
     8. **Удалить файлы из S3** (опция: оставлять на N дней для повторного анализа без перекачивания — конфиг `DeepAnalysis:KeepAttachmentsHours = 24`)
     9. Удалить `TenderAttachment` записи или пометить `DeletedAt`
   - [ ] `[DisableConcurrentExecution(timeoutSeconds: 600)]` чтобы не запустить два job'а на один тендер одновременно
   - [ ] Retry: 3 раза с экспоненциальной задержкой (5 мин, 30 мин, 2 часа). При фейле помечаем `DeepAnalysis.Status = "failed"` с сообщением.

   **Этап 6 — Cost guards (КРИТИЧНО, без этого не запускаем) (~2 часа)**
   - [ ] **Pre-filter:** анализируем только тендеры с `TenderScore.Profitability >= 50`. Отсекает ~70% мусорных закупок. Это значит DeepAnalysisJob ставится в очередь **после ScoringJob**, не параллельно с RSS. Цепочка: `RSS → HTML enrich → Scoring → (если Profitability ≥ 50) → DeepAnalysis`.
   - [ ] **Hard cap на стоимость одного анализа:** если документов суммарно > 200 000 символов после обрезания — пропустить с пометкой `Skipped: too large`.
   - [ ] **Daily budget guard:** новая сущность `DailyTokenUsage(Date, TokensIn, TokensOut, EstimatedCost)`. Перед каждым DeepAnalyze проверяем — если `EstimatedCost` за сегодня > `$X` (конфиг `OpenAI:DailyBudgetUSD = 20`), JOB останавливается до завтра, шлёт alert (через Yandex SMTP на твой email).
   - [ ] **Кеш по `AttachmentsFingerprint`:** если у нас уже есть DeepAnalysis с тем же fingerprint (например, один тендер на разных площадках) — переиспользуем без перерасчёта. Маловероятно в рамках одной площадки, но дешёво в реализации.
   - [ ] **Логирование:** каждый DeepAnalyze пишет в `DailyTokenUsage` через transactional update. Раз в день crontab генерирует отчёт «за сегодня проанализировано X тендеров, токенов Y, ~$Z».

   **Этап 7 — Hangfire job: UpdateCheckJob (~2 часа)**
   - [ ] Каждый час recurring job — проверка изменений на zakupki.gov.ru для тендеров за последние 30 дней.
   - [ ] Алгоритм:
     1. Запросить тендеры где `DeepAnalysis != null AND PublishedAt > now - 30d`
     2. Для каждого: HTML-запрос на детальную страницу → HtmlParser извлекает дату `UpdatedAt`
     3. Сравнить с `Tender.UpdatedAt` в БД
     4. Если новая дата > старой → обновить `Tender.UpdatedAt` → enqueue `DeepAnalysisJob` с флагом `ForceReanalyze=true` (он сравнит новый `AttachmentsFingerprint` со старым в `DeepAnalysis` — если совпал, ничего не делает; если изменился — переанализирует)
   - [ ] Лимит: проверяем не более 500 тендеров за час (TakeOldestUpdatedAt), чтобы не ддосить zakupki

   **Этап 8 — API endpoints (~1 час)**
   - [ ] `GET /api/tenders/{id}/deep-analysis` — для Pro-юзеров. Возвращает `DeepAnalysisDTO` или 404 если ещё не проанализировано. Для Free-юзеров — 403 `{error: "pro_only"}`.
   - [ ] `POST /api/tenders/{id}/request-reanalysis` — для Pro, rate-limit 5/день. Enqueue DeepAnalysisJob с `ForceReanalyze=true`. Возвращает 202.
   - [ ] `GET /api/tenders/{id}/deep-analysis/status` — для polling в UI (`pending` / `done` / `failed`).

   **Этап 9 — Frontend (Flutter, ~4 часа)**
   - [ ] На `TenderScreen` новая вкладка «Глубокий анализ» (рядом с «Описание», «AI-оценка», «Ваша оценка»). Видна всем, контент — по Pro-статусу.
   - [ ] Если Pro и `DeepAnalysis != null` → красивая верстка: Summary блок, чек-лист требований, deadline-таймер, риски с цветовой подсветкой, итоговая рекомендация большой плашкой.
   - [ ] Если Pro и анализ в процессе (404) → «Анализ в очереди, попробуйте через несколько минут» + опциональный pull-to-refresh.
   - [ ] Если Free → paywall-плашка: «Глубокий AI-анализ — Pro-фича. Узнайте сильные и слабые стороны тендера до подачи заявки» + кнопка `Оформить Pro`.
   - [ ] Кнопка «Обновить анализ» (для Pro) с подтверждением — если юзер видит что данные тендера изменились но анализ старый. Лимит 5/день.

   **Этап 10 — Тесты и наблюдение (~2 часа)**
   - [ ] Юнит-тесты для `DocumentDownloader`, `PdfTextExtractor`, `DocxTextExtractor` на тестовых файлах.
   - [ ] Интеграционный тест: один реальный тендер → весь pipeline → проверить что в БД появился `DeepAnalysis`.
   - [ ] Дашборд Hangfire показывает `DeepAnalysisJob` метрики (success/fail, среднее время).
   - [ ] Алерты по email если `DailyTokenUsage.EstimatedCost` за день > 80% от бюджета.

   ---

   ### Когда делать

   **После** MVP-релиза в RuStore и появления **минимум 50 платящих Pro-юзеров**. Раньше это нерентабельно — токены превысят выручку с подписок. На 50 юзерах при 699₽ × 50 = 35к ₽/мес → можно тратить $200-300 на токены ≈ 18-27к ₽ → бюджет ~$15/день, при умных guards уложимся.

   ### Долгосрочный потенциал (Pro+ тариф)

   Когда стабильно 500+ Pro юзеров — можно ввести **Pro+ тариф** (~1499 руб/мес) с premium-моделью (gpt-4o вместо gpt-4o-mini) для deep analysis. Premium дает: глубже понимание требований, лучше выявление рисков, более качественная рекомендация. Pro же остаётся на mini-модели. Экономика устаканится: топовые тендеры — на gpt-4o, остальные — на mini.

### 🔴 Перед деплоем (блокеры)

**Безопасность:**
- [ ] Закрыть Hangfire dashboard авторизацией (`/hangfire` сейчас открыт)
- [x] `OpenAI:ApiKey` из `appsettings.json` → user-secrets для локалки (для прода — env-переменные на VPS)
- [x] `Jwt:Key` в user-secrets (минимум 32 символа для HS256)
- [x] `ConnectionStrings:DefaultConnection` в user-secrets
- [ ] `appsettings.json` без секретов (сейчас "SET_IN_USER_SECRETS" placeholder'ы — на прод нужны env-переменные с двойным подчёркиванием: `Jwt__Key`, `OpenAI__ApiKey`, `ConnectionStrings__DefaultConnection`)
- [x] Капча на `/auth/send-code` — Cloudflare Turnstile (invisible). На `/login` пока нет
- [ ] Привязать политику `"auth"` к `/login` через `[EnableRateLimiting("auth")]` (на `/send-code` уже привязана)
- [ ] ForwardedHeaders middleware для реального IP за прокси
- [ ] Newtonsoft.Json 11.0.1 → ≥13.0.1 (CVE)
- [ ] Refresh tokens + logout + revoke

**Функциональность:**
- [x] `RssParser`: `test_rss.xml` → HttpClient (с `?recordsPerPage=_500`)
- [x] OpenAI: подключён через proxyapi.ru, модель `openai/gpt-4o-mini`
- [x] Удалена заглушка `ParseQuery` — фильтры настраиваются через чат
- [ ] Middleware ошибок (единый формат 500)
- [ ] Endpoint `POST /api/search/{id}/toggle-notifications`
- [ ] `IsUserPro(user)` хелпер + проверки в endpoints
- [ ] 44-ФЗ ea615 шаблон страницы (`EnrichFrom44_ea615` или универсализация селекторов)
- [ ] **Промпт `DeepAnalyze` — финальная вычитка перед запуском DeepAnalysisJob в продакшне.** В первом тесте (14.05.2026, тендер на реагенты ИФА для ЦРБ Ноглики, gpt-4o-mini, 15.6k токенов) GPT выдал семантически противоречивый результат: `regionalAvailability=90` («много поставщиков») при одновременном risk «отсутствие аналогов на российском рынке → ограничение конкуренции». Похоже модель путает «общая доступность медицинских поставщиков» с «поставщиков именно этого специфического товара». Скорее всего нужно: (1) явно прописать в промпте что components Competition оценивают конкуренцию ПО ЭТОЙ КОНКРЕТНОЙ закупке/ОКПД2, а не общую плотность поставщиков в регионе; (2) добавить cross-check: если есть risk о монополии/уникальном товаре — Competition.total должна быть ≤50; (3) возможно показывать GPT 1-2 примера правильных ответов (few-shot) в промпте. План: прогнать DeepAnalyze на ~20 реальных тендерах разных типов (мелкая поставка, крупная стройка, услуги, узкая ниша), собрать выборку результатов, найти повторяющиеся семантические косяки, точечно подкрутить промпт. Делать ПЕРЕД запуском DeepAnalysisJob в проде — после релиза любая правка промпта = переанализ всех тендеров = деньги.
    - **Дополнительный сигнал (14.05.2026, первый прогон DeepAnalysisJob на проде):** все 4 успешно проанализированных тендера получили `OverallScore=75` и `Recommendation="participate"`. Это либо тендеры реально похожи (маловероятно), либо GPT тянется к "безопасной" середине нашей шкалы Metacritic. Возможные правки: (1) убрать из промпта явное упоминание "75" в примере шкалы; (2) более жёстко описать дифференциаторы — что должно быть конкретно чтобы получить 90 vs 60; (3) проверить распределение OverallScore по выборке 20+ тендеров — должно быть нормальное, не точка-в-75.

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
- [ ] **Расширить HtmlParser — недостающие метаданные тендера.** Сейчас тащим ~30% полезной информации с детальной страницы (Customer, дедлайны, цена). Не парсим: способ закупки, обеспечение заявки/контракта, ОКПД2/ОКВЭД, объекты закупки (товары/услуги с количеством), требования к участнику из самого извещения (лицензии, СРО, опыт), критерии оценки заявок, история изменений тендера. Пройтись по реальным страницам 44-ФЗ и 223-ФЗ, дописать `EnrichFrom44` / `EnrichFrom223`, при необходимости добавить новые поля в `Tender` / `Customer` / `TenderProcedure`. Делать **параллельно** или **после** Deep Analysis — не блокирует.
- [ ] **Расширить `DocumentTextExtractor` — старые форматы.** Сейчас поддержаны `.pdf`, `.docx`, `.xlsx`. Не поддержаны: `.doc`/`.xls` (старые бинарные форматы Office — нужен NPOI), `.odt`/`.ods` (OpenDocument — нужен AODL или подобное), `.rtf`. На MVP помечаем `Skipped`. Добавлять когда выявим что эти форматы реально встречаются на zakupki в значимой доле тендеров.
- [ ] **OCR для сканированных PDF.** Сейчас PDF без текстового слоя помечается `OcrNeeded=true` и пропускается. Часть тендеров (особенно старых заказчиков) выкладывает документы как сканы. Решения: (а) Tesseract в Docker-контейнере (+500MB на runtime, надо подбирать языки), (б) платный OCR-API (Yandex Vision, Azure Computer Vision). Стоимость OCR может быть значимой → добавить отдельный бюджет-гайд для OCR-вызовов.
- [ ] **HtmlParser: 44-ФЗ другие типы процедур.** `ExtractDocumentLinks` сейчас тестирован на `ea20` (электронный аукцион). Другие типы 44-ФЗ — `ea615`, `ok20` (открытый конкурс), `zk20` (запрос котировок), `epo20` (запрос предложений) — могут иметь другую вёрстку. Когда DeepAnalysisJob начнёт ловить тендеры этих типов и валиться на пустом списке документов — добавить ветки в `ExtractDocumentLinks44` под каждый шаблон.

### 📱 Flutter (мелкие задачи)

- [x] Flutter проект + зависимости (dio, go_router, flutter_secure_storage, url_launcher).
- [x] Feature-based структура `lib/features/{auth, tenders, saved, profiles, chat}/`.
- [x] `lib/core/api/api_client.dart` (dio + JWT interceptors).
- [ ] `firebase_messaging` подключение (когда дойдёт до push).
- [ ] Модель `Tender` с полем `source` (опц., готовность к мульти-источнику).
- [ ] `TenderCard` принимает `showSourceBadge: bool` (на MVP false).
- [ ] Тексты универсальные ("госзакупки и тендеры", не "zakupki.gov.ru").
- [ ] `<queries>` в `AndroidManifest.xml` для url_launcher (Android 11+).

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
- [ ] Привязать NS-серверы к Cloudflare — нужно для Cloudflare Tunnel named и в целом удобного управления DNS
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

**OpenAI прокси (proxyapi.ru):** работает в обе стороны — и из РФ-VPS, и из Railway/AWS. Так что эта часть инфраструктуры от региона деплоя не зависит.

**Firebase / Google Play:** Доступ к Google-сервисам с РФ-VPS возможен через прокси/VPN на уровне приложения. Альтернатива push — собственный сервер push'ей через WebSocket (но это лишняя работа на старте, лучше Firebase + прокси).

### 📦 Дистрибуция APK

- [ ] Google Play Console (одноразовый взнос $25, 7 дней review)
- [ ] RuStore (бесплатно, важно для российского рынка после потенциального ухода Google Play)
- [ ] Подпись APK: production keystore, бэкапить в безопасное место
- [ ] Versioning (semver в `pubspec.yaml`, build numbers в Android Studio gradle)
