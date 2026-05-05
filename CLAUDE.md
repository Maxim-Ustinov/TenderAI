# TenderAI

Мобильное приложение (Flutter) для участников госзакупок РФ. Юзер описывает что ищет → GPT парсит в фильтры → бэк мониторит `zakupki.gov.ru` → push-уведомления + AI-оценка.

**Аудитория:** ИП/малые ООО без тендерного отдела. Не для крупняка (у них Контур).
**MVP scope:** 44-ФЗ + 223-ФЗ через `zakupki.gov.ru`. Коммерческие площадки — после релиза.
**Pro:** 699 руб/мес.

---

## Ключевые архитектурные решения

**Двухступенчатый парсинг.** `RssParser` достаёт только URL+ExternalId+PublishedAt новых тендеров и enqueue'ит `HtmlParseJob`. `HtmlParser` (HtmlAgilityPack) парсит HTML страницы тендера, заполняет всё остальное. RSS даёт мало инфы — основное живёт в HTML.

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

**Бэкенд:** ASP.NET Core (.NET 10), PostgreSQL + EF Core (с OwnsOne), Hangfire, OpenAI SDK (`gpt-4o-mini`), HtmlAgilityPack.
**Фронтенд:** Flutter, flutter_bloc, dio, go_router, flutter_secure_storage, firebase_messaging, url_launcher.
**Деплой (НЕ сделано):** Railway, Supabase, Firebase, Google Play + RuStore, ЮKassa, прокси OpenAI (proxyapi.ru/vsegpt.ru) для России.

---

## Структура проекта

```
SmartTender/
  TenderAI.API/                           ← http://localhost:5033
    Program.cs                            ← DI, JWT, Hangfire, RateLimiter, OpenAIClient singleton
    Controllers/
      AuthController.cs                   ← /api/auth/register, /login
      SearchController.cs                 ← /api/search/Create, GetProfiles, PUT/DELETE {id:guid}
      TenderController.cs                 ← /api/tenders/TendersFeed (PagedResult), /{id}
      NotificationController.cs           ← /api/notifications/toggle (мастер-свитч на User)
      GptController.cs                    ← /api/gpt/chat/{profileId}, /apply/{profileId}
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
      SearchProfileService                ← CRUD + auto-recreate default при удалении последнего
      TenderService                       ← GetTendersForUser → PagedResult. ApplyFilters static
                                            (Keywords, LawType, Stage, RegionCodes, MinProfitability >=, PriceFrom/To).
      GptService                          ← ParseQuery (ЗАГЛУШКА), ScoreTender (числа 0-100), ChatReply, ApplyChatToProfile.
                                            BuildChatSystemPrompt, BuildApplySystemPrompt. SemaphoreSlim(20).
                                            Инжектит OpenAIClient (singleton).
                                            (TODO Этап 2: ChatReply → структурный JSON; ApplyChatToProfile → удалить)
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
      RssParser.cs                        ← class Parser. Только Url + ExternalId + PublishedAt.
                                            Дедуп через HashSet (один SQL). Enqueue HtmlParseJob если есть новые.
                                            (TODO: переключить test_rss.xml → HttpClient)
      HtmlParser.cs                       ← EnrichTender(Tender, html). ExtractSections → Dictionary<string,string>.
                                            Хелперы ParseDecimal, ParseDate. Использует RegionMap.GetCode().
    Jobs/
      HtmlParseJob                        ← Take(30) where Customer==null, HTTP GET, EnrichTender, 500мс delay,
                                            [DisableConcurrentExecution]. Зарегистрирован через AddHttpClient<>.
      ScoringJob                          ← Take(50) where !TenderScores.Any(), OpenAI ScoreTender (числа 0-100),
                                            batch SaveChanges, [DisableConcurrentExecution]. UNIVERSAL only —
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

## Что работает (Postman-протестировано)

**Auth:** `POST /register` (создаёт default profile, возвращает JWT 7 дней), `POST /login`.
**Search profiles:** `POST /Create` (GPT-парсинг — заглушка), `GET /GetProfiles`, `PUT /{id}`, `DELETE /{id}` (auto-recreate "Все тендеры").
**Tenders:** `GET /TendersFeed?profileId=&page=&pageSize=` → `PagedResult<Tender>`. `GET /{id}`.
**Notifications:** `POST /toggle` (мастер-свитч).
**GPT:** `POST /chat/{profileId}` — оркестрация: ChatReply → save profile → top-20 тендеров → персональный скор для Pro → `ChatActionResult` (rate-limit 5/мин, Free 3/день). ⚠️ **Не протестировано вживую** — нужен рабочий OpenAI.
**Saved:** `POST /Save/{id}`, `DELETE /{id}`, `GET /GetSaved` (с Include Tender).
**Hangfire dashboard:** `/hangfire` (TODO: закрыть авторизацией).

---

## Что НЕ реализовано

**Бэкенд:**
- Реальный OpenAI (заглушка `ParseQuery`; `ScoreTender`/`ChatReply`/`ScorePersonalBatch` падают на 429 — нужен баланс/прокси)
- Реальный RSS парсер (используется `test_rss.xml`)
- Middleware для ошибок
- Refresh tokens / logout / revoke (JWT 7 дней — костыль)
- reCAPTCHA на /register
- Rate limit на /login (политика `"auth"` зарегистрирована, но не привязана)
- ForwardedHeaders middleware (для реального IP за прокси)
- Endpoint `POST /api/search/{id}/toggle-notifications` (per-profile)
- Free/Pro проверки в endpoints (поля есть, логика не везде)
- ЮKassa, Firebase push

**Фронтенд:**
- Готово: TendersScreen с пагинацией и фильтрами, TenderScreen, TenderCard, SavedTendersScreen, swipe-to-save через Dismissible, AppBar bookmark-кнопка.
- Не начат: ChatScreen (главный экран чата с GPT), OnboardingScreen, SettingsScreen, PaywallScreen, SearchProfilesScreen (CRUD профилей).
- Auth (Login/Register) — частично, статус не финальный, нужно проверить.
- Финальный дизайн (цвета, шрифты, тёмная тема) — не делали.

---

## Технические заметки

- .NET 10, PostgreSQL `tenderai`, JWT BCrypt 7 дней
- DI: `OpenAIClient` — Singleton; `HtmlParseJob` через `AddHttpClient<>`; всё остальное — Scoped
- Команды миграций: `dotnet ef migrations add NAME --project TenderAI.Infrastructure --startup-project TenderAI.API`
- **HtmlParser таймзоны:** игнорирует `(МСК+N)`. Время хранится с пометкой UTC, но фактически смещено. Для сортировки норм. На MVP допустимо.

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

   ⚠️ Бэк (Этапы 1-4) написан, но **не протестирован вживую** — заблокировано отсутствием рабочего OpenAI. Синтаксически проходит, через Postman провалидируется только после подключения proxyapi/vsegpt.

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
- [ ] `OpenAI:ApiKey` из `appsettings.json` → env переменные (Railway)
- [ ] `appsettings.json` в `.gitignore`
- [ ] reCAPTCHA v3 на `/register`
- [ ] Привязать политику `"auth"` к `/login` через `[EnableRateLimiting("auth")]`
- [ ] ForwardedHeaders middleware для реального IP за прокси
- [ ] Newtonsoft.Json 11.0.1 → ≥13.0.1 (CVE)
- [ ] Refresh tokens + logout + revoke

**Функциональность:**
- [ ] `RssParser`: `test_rss.xml` → HttpClient
- [ ] OpenAI: пополнить или прокси (proxyapi.ru/vsegpt.ru), убрать заглушку `ParseQuery`
- [ ] Middleware ошибок (единый формат 500)
- [ ] Endpoint `POST /api/search/{id}/toggle-notifications`
- [ ] `IsUserPro(user)` хелпер + проверки в endpoints

### 🟡 Технический долг

- [ ] Email: `[RegularExpression]` (3 домена) → `[EmailAddress]`
- [ ] Name/Password regex ослабить (сейчас запрещены пробелы и кириллица)
- [ ] `AlertRepository.Add` — убрать SaveChanges из одиночного Add
- [ ] Хелпер "создать default профиль" (дублируется в Register и DeleteProfile)
- [ ] Удалить неиспользуемые методы (`ITenderRepository.GetAll()`)
- [ ] Null-check ordering в `SearchProfileService.UpdateProfile`
- [ ] Hangfire `UsePostgreSqlStorage(string)` → новый overload
- [ ] HtmlParser таймзоны: учитывать `(МСК+N)` в `ParseDate`
- [ ] `GptService.ParseQuery` — раскомментировать реальный вызов + семафор
- [ ] Семафор таймаут: `WaitAsync(TimeSpan.FromSeconds(30))`
- [ ] `ApplyChatToProfile` — учитывать в дневном лимите (сейчас только rate limit)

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
- [ ] Google OAuth (опц.)

### 🚀 Деплой (этап 7)

- [ ] Supabase (Postgres) + Firebase (push) + Railway (бэк)
- [ ] Google Play + RuStore (APK)
- [ ] Все env в Railway (OpenAI, JWT, DB, Firebase)
- [ ] Прокси для OpenAI если из России
