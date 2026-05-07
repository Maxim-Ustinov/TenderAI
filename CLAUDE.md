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

6. **После релиза — Глубокий анализ тендеров (Pro-фича)**

   *Принцип:* on-demand анализ конкретного тендера по запросу Pro-юзера. Парсер достаёт документы из вкладки "Документы" (PDF/DOCX), извлекает текст, отдаёт GPT, результат кэшируется в БД на ID тендера. Если другой юзер запрашивает тот же тендер — получает кэш моментально. Вторая проверка: сверяет файлы (size+lastModified или хэш), если документы обновились — пересчёт. Glubokiy анализ показывается как **обогащение** карточки/детального экрана, **не как фильтр**.

   - [ ] Сущности: `TenderAttachment` (метаданные файлов), `DeepAnalysis` (GptSummary, GptRiskAssessment, GptRequirements JSON, LastAnalyzedAt, SourceFingerprint)
   - [ ] HtmlParser расширение: парсинг вкладки "Документы" (URL отдельный)
   - [ ] Файлы хранить в S3-совместимом storage (Supabase Storage / Yandex Object Storage), не в Postgres
   - [ ] PDF/DOCX text extraction (`PdfPig`, `DocumentFormat.OpenXml`). Сканированные PDF → "не поддерживается" на MVP, OCR (Tesseract) — позже
   - [ ] Hangfire `DeepAnalysisJob`: download → extract → GPT → save
   - [ ] Endpoint `POST /api/tenders/{id}/deep-analysis` (202 + jobId), `GET /status` или Firebase push
   - [ ] Дневной лимит даже для Pro (например, 20/день) — апсейл "Pro+" если упрётся
   - [ ] Кэш-инвалидация: сверка size+lastModified на HEAD-запросах либо по `tender.UpdatedAt > LastAnalyzedAt`

   *Долгосрочно (когда стабильно ≥1000 Pro-подписчиков, окупает $500–2500/мес токены):* две нейронки. Первая автоматом анализирует **все** новые тендеры, заполняет JSON-метаданные (сложность, риски, требования). Вторая (чат-агент) видит эти метаданные и фильтрует ленту по ним. Сейчас экономически нецелесообразно.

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

### 📱 Flutter (мелкие задачи)

- [x] Flutter проект + зависимости (dio, go_router, flutter_secure_storage, url_launcher).
- [x] Feature-based структура `lib/features/{auth, tenders, saved, profiles, chat}/`.
- [x] `lib/core/api/api_client.dart` (dio + JWT interceptors).
- [ ] `firebase_messaging` подключение (когда дойдёт до push).
- [ ] Модель `Tender` с полем `source` (опц., готовность к мульти-источнику).
- [ ] `TenderCard` принимает `showSourceBadge: bool` (на MVP false).
- [ ] Тексты универсальные ("госзакупки и тендеры", не "zakupki.gov.ru").
- [ ] `<queries>` в `AndroidManifest.xml` для url_launcher (Android 11+).

### 💳 Оплата (этап 6)

- [ ] YuKassa `PaymentController` + webhook
- [ ] Обновление `User.IsPro`/`ProExpiresAt` после оплаты
- [ ] Cron job на проверку истечения подписки

### 🌐 Бренд + социальный auth (этап 6.5 — отложено)

*Требует верификацию через Госуслуги для Yandex OAuth-приложения и покупки домена. Делается одним блоком, потому что всё взаимосвязано.*

**1. Покупка домена**
- [ ] Купить `.ru` через reg.ru / nic.ru (~199 ₽/год) или `.com` через Cloudflare Registrar (~$10/год)
- [ ] Привязать NS-серверы к Cloudflare (если домен не у CF) — нужно для Cloudflare Tunnel named и в целом удобного управления DNS
- [ ] Имя на выбор: smarttender.ru / tenderai.ru / что-то ещё

**2. Корпоративная почта через Yandex 360 для бизнеса**
- [ ] Подключить домен к Yandex 360 (бесплатный тариф до 3 человек)
- [ ] Создать ящик `noreply@<домен>` для системных писем (письма с кодом верификации)
- [ ] DKIM/SPF/DMARC настраиваются автоматически Yandex 360
- [ ] Заменить SMTP-креды в user-secrets:
  - `Smtp:Username` → `noreply@<домен>`
  - `Smtp:Password` → новый пароль приложения (Yandex 360 → Безопасность)
  - `Smtp:From` → `noreply@<домен>`
  - `Smtp:Host` остаётся `smtp.yandex.ru`
- [ ] Перевыпустить Cloudflare Turnstile site (добавить production-домен в hostnames)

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
