# TenderAI — Мобильное приложение для мониторинга тендеров

## Что мы строим

Мобильное приложение (Flutter) для участников госзакупок. Пользователь описывает словами что ищет — GPT переводит это в параметры поиска — система мониторит zakupki.gov.ru и отображает новые тендеры в приложении с push-уведомлениями и AI-оценкой выгодности.

**Целевая аудитория:**
- Новички — ИП и ООО которые хотят попробовать тендеры впервые
- Опытные одиночки — ИП которые мониторят вручную
- Малые компании без тендерного отдела

**Не наша аудитория:** крупные компании с тендерными отделами (у них Контур).

**Scope MVP — только 44-ФЗ.** 223-ФЗ — версия 2.0.

**Цена подписки Pro: 699 руб/мес**

---

## Стек

### Бэкенд (ГОТОВ)
- ASP.NET Core (.NET 10)
- PostgreSQL + Entity Framework Core
- Hangfire — планировщик задач (раз в 3 минуты)
- OpenAI SDK для .NET (gpt-4o-mini) — пока заглушка, нет оплаты
- Firebase Admin SDK — push уведомления (не реализовано)

### Мобильное приложение (СЛЕДУЮЩИЙ ЭТАП)
- Flutter (Dart)
- flutter_bloc — state management
- dio — HTTP клиент
- firebase_messaging — push уведомления
- go_router — навигация
- flutter_secure_storage — хранение токенов

### Инфраструктура
- Railway — хостинг бэкенда
- Supabase — PostgreSQL в облаке
- Firebase — push уведомления
- Google Play + RuStore — публикация
- ЮKassa — российский эквайринг (не реализовано)

---

## Структура проекта (текущая)

```
SmartTender/
  TenderAI.slnx
  CLAUDE.md
  test_rss.xml                            ← тестовый XML (для локальной разработки без VPN)

  TenderAI.API/                           ← запускается на http://localhost:5033
    Program.cs                            ← DI, JWT auth, Hangfire, запуск
    appsettings.json                      ← строка подключения PostgreSQL + JWT ключ + OpenAI ключ
    Controllers/
      AuthController.cs                   ← POST /api/auth/register, POST /api/auth/login
      SearchController.cs                 ← POST /api/search/Create, GET /api/search/GetProfiles, DELETE /api/search/{id}
      TenderController.cs                 ← GET /api/tenders/TendersFeed
      NotificationController.cs          ← POST /api/notifications/toggle

  TenderAI.Core/
    Entities/
      User.cs                             ← Id, Email, PasswordHash, Name, NotificationsEnabled, CreatedAt
      Tender.cs                           ← Id, ExternalId, Title, TenderType, Budget, Deadline, CustomerName, RegionCode, Url, LawType, Stage, PublishedAt, UpdatedAt, TenderScore?
      SearchProfile.cs                    ← Id, UserId, User?, RawQuery, ParsedParams(JSON), IsActive, CreatedAt
      TenderScore.cs                      ← Id, TenderId, Tender?, Profitability, Competition, WinChance, Reasoning, CreatedAt
      Alert.cs                            ← Id, UserId, User?, TenderId, Tender?, SentAt
      Payment.cs                          ← Id, UserId, User?, Amount, Status, YukassaPaymentId, CreatedAt
    DTOs/
      UserDTO.cs
      AuthResult.cs                       ← Token + User
      RegisterRequest.cs                  ← Email, Name, Password
      LoginRequest.cs                     ← Email, Password
      SearchProfileDTO.cs                 ← Id, UserId, RawQuery, ParsedParams, IsActive, CreatedAt
      ParsedSearchParams.cs               ← Keywords, RegionCodes, Stage, LawType, MinProfitability (List<string>), PriceFrom, PriceTo (decimal?)
    Interfaces/
      IUserRepository.cs                  ← Add, GetByEmail, UpdateNotifications, GetUsersWithNotifications
      ISearchRepository.cs                ← Add, GetByUserId, Delete
      ITenderRepository.cs                ← GetAll (с Include TenderScore)
      IAlertRepository.cs                 ← Exists, Add
      IScoreRepository.cs                 ← Add, GetByTenderId
    Services/
      AuthService.cs                      ← Register, Login, GenerateToken (BCrypt + JWT)
      SearchProfileService.cs             ← CreateProfile, GetByUserId, DeleteProfile
      TenderService.cs                    ← GetTendersForUser (фасетная фильтрация + DistinctBy)
      GptService.cs                       ← ParseQuery (заглушка), ScoreTender (заглушка — нет OpenAI)

  TenderAI.Infrastructure/
    Database/
      AppDbContext.cs                     ← DbSet для всех сущностей
    Migrations/
      InitialCreate, AddTenders, AddRemainingModels, AddNotifications
    Repositories/
      UserRepository.cs
      SearchRepository.cs
      TenderRepository.cs                 ← GetAll с .Include(t => t.TenderScore)
      AlertRepository.cs
      ScoreRepository.cs
    ExternalServices/
      RssParser.cs                        ← читает test_rss.xml (заглушка), парсит XML+HTML через XDocument+Regex, сохраняет в БД с дедупликацией по ExternalId
    Jobs/
      DailyMonitoringJob.cs               ← Run(): алерты для пользователей + ScoreNewTenders()
```

---

## Что работает (протестировано через Postman)

- `POST /api/auth/register` — регистрация
- `POST /api/auth/login` — логин, возвращает JWT
- `POST /api/search/Create` — создать профиль поиска (GPT заглушка)
- `GET /api/search/GetProfiles` — список профилей пользователя
- `DELETE /api/search/{id}` — удалить профиль
- `GET /api/tenders/TendersFeed` — лента тендеров с фасетной фильтрацией
- `POST /api/notifications/toggle` — вкл/выкл уведомления
- Hangfire dashboard: `http://localhost:5033/hangfire`
- `rss-parser` job — каждые 3 минуты
- `monitoring` job — каждые 3 минуты (алерты + оценка новых тендеров)

---

## Что НЕ реализовано (делать с Flutter)

- Firebase push уведомления
- ЮKassa оплата
- `GET /api/tenders/{id}` — детальная страница тендера
- Middleware для обработки ошибок
- Free/Pro разграничение (поля в User есть, логика не написана)
- Реальный OpenAI (заглушка в GptService — нет денег на счету, решить)
- Реальный RSS парсер (переключить с test_rss.xml на HttpClient)

---

## Фасетная фильтрация тендеров

`ParsedSearchParams` содержит:
- `Keywords` — поиск по Title
- `LawType` — 44-ФЗ / 223-ФЗ
- `Stage` — этап размещения
- `RegionCodes` — регионы
- `PriceFrom` / `PriceTo` — диапазон бюджета
- `MinProfitability` — минимальная оценка GPT (high/medium/low)

Если список пустой — фильтр не применяется. Результат дедуплицируется по Id.

---

## Источник данных — RSS-фид zakupki.gov.ru

- URL: `https://zakupki.gov.ru/epz/order/extendedsearch/rss.html`
- Архитектура: один парсер качает ВСЕ тендеры → сохраняет в БД → пользователи получают отфильтрованные данные
- Парсинг: XDocument для XML, Regex для HTML внутри `<description>`
- Дедупликация: по ExternalId перед сохранением
- Для локальной разработки: `File.ReadAllTextAsync("test_rss.xml")` (VPN блокирует сайт)
- В продакшене: переключить на `HttpClient.GetStringAsync(url)`

---

## TenderScore — AI оценка

- GPT оценивает каждый новый тендер **один раз** при парсинге
- Результат кэшируется в таблице `TenderScores`
- Повторно не оценивается (проверка через `IScoreRepository.GetByTenderId`)
- Модель: `gpt-4o-mini`
- Free: статичная оценка (одна на весь срок)
- Pro версия 2.0: переоценка раз в 24 часа для активных тендеров

---

## DailyMonitoringJob

1. Берёт всех пользователей с `NotificationsEnabled = true`
2. Для каждого вызывает `TenderService.GetTendersForUser(userId)`
3. Проверяет алерты — не отправляли ли уже (через `IAlertRepository.Exists`)
4. Сохраняет новые алерты в БД
5. Вызывает `ScoreNewTenders()` — оценивает тендеры без TenderScore

Push уведомления (Firebase) — не реализованы, добавить с Flutter.

---

## GPT промпты

### Парсинг запроса пользователя
```
Ты помощник для поиска госзакупок в России по 44-ФЗ и 223-ФЗ.
Пользователь описывает что хочет найти на естественном языке.
Извлеки параметры поиска.

Коды регионов: Москва=77, СПб=78, МО=50, Екатеринбург=66,
Новосибирск=54, Казань=16, Краснодар=23, Ростов=61

Основные коды ОКПД2:
62.01 — разработка ПО, 62.02 — IT консалтинг, 81.21 — уборка зданий
43 — строительные работы, 71 — архитектура, 85 — образование
86 — здравоохранение, 55 — проживание, 56 — питание

Верни ТОЛЬКО валидный JSON:
{
  "keywords": ["ключевое слово"],
  "regionCodes": ["77"],
  "priceFrom": null,
  "priceTo": null,
  "okpdCodes": ["62.01"]
}
```

### Оценка тендера
```
Ты эксперт по госзакупкам в России. Оцени тендер для малого бизнеса.

Верни ТОЛЬКО валидный JSON:
{
  "profitability": "high|medium|low",
  "competition": "high|medium|low",
  "win_chance": "high|medium|low",
  "reasoning": "2-3 предложения на русском"
}
```

---

## Технические заметки

- **Runtime:** .NET 10, в .csproj добавлен `AllowMissingPrunePackageData`
- **БД:** PostgreSQL локально, база `tenderai`, пользователь `postgres`
- **JWT:** BCrypt хеширование, токены 1 час, claim `ClaimTypes.NameIdentifier` = userId
- **DI:** все сервисы `AddScoped`, Hangfire jobs тоже `AddScoped`
- **NuGet:** Hangfire.Core + Hangfire.PostgreSql + Hangfire.AspNetCore, OpenAI, Npgsql.EF, JwtBearer, BCrypt.Net-Next
- **dotnet-ef** установлен глобально, PATH в `~/.zshrc`
- Команды миграций: `dotnet ef migrations add NAME --project TenderAI.Infrastructure --startup-project TenderAI.API`

---

## Freemium модель

| Функция | Free | Pro (699 руб/мес) |
|---------|------|-------------------|
| Профилей поиска | 1 | 10 |
| AI оценка тендеров | статичная | статичная (2.0: динамичная) |
| История тендеров | 7 дней | 90 дней |
| Регионов | 1 | Все |

---

## Метрики успеха

```
10  платящих = валидация идеи
50  платящих = 35,000 руб/мес
150 платящих = 100,000+ руб/мес
```

---

## Этапы разработки

### ЭТАП 1-4 — Бэкенд (ЗАВЕРШЁН)
- [x] N-Layer архитектура (API, Core, Infrastructure)
- [x] PostgreSQL + EF Core + миграции
- [x] JWT авторизация (BCrypt + JWT)
- [x] RSS парсер (XDocument + Regex + Hangfire)
- [x] Все модели: User, Tender, SearchProfile, TenderScore, Alert, Payment
- [x] Все репозитории и интерфейсы
- [x] SearchProfileService + контроллер (Create, GetProfiles, Delete)
- [x] TenderService с фасетной фильтрацией
- [x] GptService (ParseQuery + ScoreTender — заглушки)
- [x] DailyMonitoringJob (алерты + оценка тендеров)
- [x] NotificationController (toggle)
- [x] Hangfire dashboard
- [ ] Переключить RssParser на реальный HttpClient (убрать test_rss.xml)
- [ ] Пополнить OpenAI и убрать заглушки
- [ ] GET /api/tenders/{id} — детальная страница
- [ ] Middleware для ошибок

### ЭТАП 5 — Flutter приложение (СЛЕДУЮЩИЙ)
- [ ] Создать Flutter проект, настроить зависимости
- [ ] API client (dio + interceptors для JWT)
- [ ] Auth: регистрация + логин
- [ ] Онбординг для новичков
- [ ] Экран создания профиля поиска
- [ ] Лента тендеров с карточками
- [ ] Детальный экран тендера + AI оценка
- [ ] Настройки уведомлений
- [ ] Push уведомления (Firebase)
- [ ] Paywall экран

### ЭТАП 6 — Оплата
- [ ] ЮKassa PaymentController + webhook
- [ ] Логика Free/Pro

### ЭТАП 7 — Деплой
- [ ] Railway (бэкенд)
- [ ] Google Play + RuStore (APK)

---

## TODO (актуальное)

### 🔴 Перед деплоем (блокеры)

**Безопасность:**
- [ ] Оградить Hangfire dashboard авторизацией (сейчас `/hangfire` открыт всем)
      Пример: `app.MapHangfireDashboard("/hangfire", new DashboardOptions { Authorization = new[] { new HangfireLocalhostAuthFilter() } })`
- [ ] Перенести `OpenAI:ApiKey` из `appsettings.json` в env переменные (Railway → Environment Variables)
- [ ] Убедиться что `appsettings.json` в `.gitignore` (если там ключи)
- [ ] reCAPTCHA v3 на `/register` (защита от ботов и спам-регистраций)
- [ ] Rate limit на `/login` — политика `"auth"`, 5 попыток/мин на IP (партиционирование по IP)
- [ ] ForwardedHeaders middleware — чтобы RateLimiter за прокси Railway видел реальный IP из `X-Forwarded-For`
- [ ] Newtonsoft.Json 11.0.1 — обновить до ≥13.0.1 (CVE high severity)

**Функциональность:**
- [ ] Переключить `RssParser` с `test_rss.xml` на реальный HttpClient (`zakupki.gov.ru/epz/order/extendedsearch/rss.html`)
- [ ] Пополнить OpenAI (или прокси proxyapi.ru/vsegpt.ru) и убрать заглушку в `GptService.ParseQuery`
- [ ] Middleware для обработки ошибок (единый формат 500-ответов)
- [ ] Проверить что `GET /api/tenders/{id}` работает (детальная страница)

**БД / EF:**
- [ ] Настроить cascade delete явно в `OnModelCreating`:
  - `User → SearchProfile`, `User → Alert`, `User → SavedTender`
  - `Tender → TenderScore`, `Tender → Alert`, `Tender → SavedTender`
- [ ] Индексы на FK-колонках (Postgres не создаёт автоматически):
  - `Alert(UserId)`, `Alert(TenderId)`
  - `SavedTender(UserId)`, `SavedTender(TenderId)`
  - `SearchProfile(UserId)`
  - `TenderScore(TenderId)`
- [ ] Миграция `ConfigureRelationshipsAndIndexes` после правок `OnModelCreating`

### 🟡 MVP фичи

- [ ] HTML-парсер страниц тендера (HtmlAgilityPack / AngleSharp) — основная информация живёт в HTML, не в RSS
- [ ] Отдельный Hangfire job `ParseTenderDetailsJob` — батчи по 30, задержка 500мс между запросами
- [ ] `SavedTender` — фичa "избранное": репозиторий, сервис, контроллер, миграция
- [ ] Endpoint `POST /api/search/{id}/toggle-notifications` (per-profile toggle уведомлений)
- [ ] Refresh tokens + logout endpoint + revoke mechanism (сейчас JWT 7 дней, временный костыль)
- [ ] Логика Free/Pro разграничения (поля `IsPro`, `ProExpiresAt` уже есть, логика не везде написана)

### 🟢 Технический долг / Рефакторинг

- [ ] Email-валидация: заменить узкий regex на `[EmailAddress]` (сейчас только 3 домена)
- [ ] Name/Password-валидация — ослабить regex (сейчас запрещены пробелы и кириллица)
- [ ] `AlertRepository.Add` — убрать `SaveChanges` из одиночного `Add`, сделать `AddRange` + `SaveChangesAsync` (см. `NotificationJob`)
- [ ] Вынести "создать дефолтный профиль" в хелпер (сейчас дублируется в `AuthService.Register` и `SearchProfileService.DeleteProfile`)
- [ ] Удалить `FilterTenders(List)` из `TenderService` если никто не зовёт (заменено на `ApplyFilters(IQueryable)`)
- [ ] Удалить `ITenderRepository.GetAll()` если не используется
- [ ] Переименовать `DbSet<SavedTender> savedTenders` → `SavedTenders` (консистентность)
- [ ] Пофиксить null-check ordering в `SearchProfileService.UpdateProfile`
- [ ] Убрать дублирующее присваивание `title` в `RssParser.UnParse` (`string? title = ...` снаружи И внутри try)
- [ ] Hangfire `UsePostgreSqlStorage(string)` — мигрировать на новый overload с Action<PostgreSqlBootstrapperOptions>
- [ ] `DateTime.Parse(pubDate)` в `RssParser` — добавить `CultureInfo.InvariantCulture` (на сервере с не-английской локалью может упасть)

### 📱 Flutter (этап 5)

- [ ] Создать Flutter проект, настроить зависимости (dio, flutter_bloc, go_router, firebase_messaging, flutter_secure_storage)
- [ ] API client с interceptors для JWT
- [ ] Auth: регистрация + логин (парсинг 400-ответов для валидационных ошибок)
- [ ] Онбординг для новичков
- [ ] Экран создания/редактирования профиля поиска
- [ ] Лента тендеров с карточками + infinite scroll (`PagedResult<Tender>`)
- [ ] Детальный экран тендера + AI-оценка
- [ ] Wire up `TenderCard.onTap` через InkWell (колбэк добавлен, не использован)
- [ ] Добавить `<queries>` тег в `AndroidManifest.xml` для `url_launcher` (Android 11+)
- [ ] Экран чата GPT с профилем (история в `flutter_secure_storage`, кнопка "Применить к профилю")
- [ ] Настройки уведомлений (глобальный toggle + per-profile)
- [ ] Push уведомления (Firebase Messaging)
- [ ] Paywall экран

### 💳 Оплата (этап 6)

- [ ] YuKassa `PaymentController` + webhook на подтверждение оплаты
- [ ] Обновление `User.IsPro` и `ProExpiresAt` после успешной оплаты
- [ ] Логика продления подписки
- [ ] Google OAuth (опционально, для удобного входа)

### 🚀 Деплой (этап 7)

- [ ] Supabase — создать Postgres instance, получить connection string
- [ ] Firebase — создать проект, получить Admin SDK credentials
- [ ] Railway — деплой бэкенда
- [ ] Google Play + RuStore — публикация APK
- [ ] Проверить что все env переменные заданы в Railway
- [ ] Настроить прокси для OpenAI (proxyapi.ru / vsegpt.ru) если работаем из России
