# TenderAI — Мобильное приложение для мониторинга тендеров

## Что мы строим

Мобильное приложение (Flutter) для участников госзакупок. Пользователь описывает словами что ищет — GPT переводит это в параметры поиска — система ежедневно мониторит zakupki.gov.ru и отображает новые тендеры в приложении с push-уведомлениями и AI-оценкой выгодности.

**Целевая аудитория (три сегмента):**
- **Новички** — ИП и ООО которые хотят попробовать тендеры впервые, не знают с чего начать
- **Опытные одиночки** — ИП которые уже участвуют но мониторят вручную
- **Малые компании без тендерного отдела** — директор сам следит за тендерами в свободное время

**Не наша аудитория:** крупные компании с тендерными отделами (у них есть Контур), профессиональные тендерные агентства.

**Главное УТП:**
- Поиск на естественном языке (не нужно знать коды ОКПД)
- AI-оценка каждого тендера (выгода, конкуренция, шанс победы)
- Тендеры отображаются прямо в приложении + настраиваемые push-уведомления
- Красивый мобильный интерфейс — у конкурентов мобайл кривой или отсутствует
- Онбординг для новичков — объясняем с нуля что такое ЭЦП, ЭТП, как подать заявку
- Freemium — бесплатно попробовать, платно использовать полностью

**Scope MVP — только 44-ФЗ:**
MVP работает только с 44-ФЗ (госзакупки). 223-ФЗ (госкомпании) — добавляем позже.

**Типы тендеров в MVP:**
- Электронный аукцион — 70% всех закупок, побеждает минимальная цена
- Запрос котировок — 20% закупок, простые небольшие суммы до 3 млн
- Конкурс — оставляем на версию 2.0 (сложнее, реже используется малым бизнесом)

---

## Стек

### Мобильное приложение
- Flutter (Dart)
- flutter_bloc — state management
- dio — HTTP клиент
- firebase_messaging — push уведомления
- go_router — навигация
- flutter_secure_storage — хранение токенов
- google_sign_in — вход через Google (опционально, добавить после MVP)

### Бэкенд
- ASP.NET Core (.NET 10)
- PostgreSQL + Entity Framework Core
- Hangfire — планировщик задач
- OpenAI SDK для .NET — интеграция с GPT
- Firebase Admin SDK — отправка push уведомлений
- SendGrid — email уведомления (резервный канал)

### Инфраструктура
- Railway — хостинг бэкенда
- Supabase — PostgreSQL в облаке
- Firebase — push уведомления
- Google Play — публикация приложения
- Cloudflare — домен

### Оплата
- ЮKassa — российский эквайринг

---

## Структура проекта (текущая)

```
SmartTender/
  TenderAI.slnx                          ← Solution (связывает все проекты)
  CLAUDE.md

  TenderAI.API/                           ← webapi, точка входа, запускается на http://localhost:5033
    TenderAI.API.csproj
    Program.cs                            ← DI, JWT auth, middleware, запуск
    appsettings.json                      ← строка подключения к PostgreSQL + JWT ключ
    Controllers/
      AuthController.cs                   ← register, login (возвращает JWT + UserDTO)
      TestController.cs                    ← временный контроллер для тестирования парсера (GET /api/test/Parser)

  TenderAI.Core/                          ← classlib, модели и бизнес-логика
    TenderAI.Core.csproj
    Entities/
      User.cs                             ← модель пользователя (Id, Email, PasswordHash, Name, CreatedAt)
      Tender.cs                           ← модель тендера (Id, ExternalId, Title, TenderType, Budget, Deadline, ...)
    DTOs/
      UserDTO.cs                          ← данные пользователя без пароля (для ответа клиенту)
      AuthResult.cs                       ← Token + User (возвращается из AuthService)
    Interfaces/
      IUserRepository.cs                  ← контракт для работы с пользователями (Add, GetByEmail)
    Services/
      AuthService.cs                      ← Register, Login, GenerateToken (BCrypt + JWT)

  TenderAI.Infrastructure/                ← classlib, БД и внешние сервисы
    TenderAI.Infrastructure.csproj
    Database/
      AppDbContext.cs                     ← контекст EF Core (DbSet<User>, DbSet<Tender>)
    Migrations/
      20260321184838_InitialCreate.cs     ← таблица Users
      20260324175757_AddTenders.cs        ← таблица Tenders
    Repositories/
      UserRepository.cs                   ← реализация IUserRepository (работает с PostgreSQL)
    ExternalServices/
      RssParser.cs                        ← парсер RSS-фида zakupki.gov.ru (в процессе: HTTP-запрос + XML парсинг + маппинг на Tender)
  test_rss.xml                            ← тестовый XML с zakupki.gov.ru (для локальной разработки без VPN)
```

## Структура проекта (целевая)

```
  TenderAI.API/
    Controllers/
      AuthController.cs
      TenderController.cs
      SearchProfileController.cs
      PaymentController.cs
    Middleware/
      ExceptionMiddleware.cs

  TenderAI.Core/
    Entities/
      User.cs
      SearchProfile.cs
      Tender.cs
      TenderScore.cs
      Alert.cs
      Payment.cs
    Interfaces/
      IUserRepository.cs
      ITenderService.cs
      IGptService.cs
      INotificationService.cs
    Services/
      AuthService.cs
      TenderService.cs
      GptService.cs
      NotificationService.cs
      PaymentService.cs

  TenderAI.Infrastructure/
    Database/
      AppDbContext.cs
      Migrations/
    Repositories/
      UserRepository.cs
    ExternalServices/
      ZakupkiApiClient.cs
      GptClient.cs
      FirebaseClient.cs
    Jobs/
      DailyMonitoringJob.cs

  TenderAI.Mobile/                        ← Flutter, создаётся на Этапе 5
    lib/
      core/
        api/
          api_client.dart
        models/
          tender_model.dart
          search_profile_model.dart
          user_model.dart
          notification_settings_model.dart
        bloc/
          auth_bloc.dart
          tender_bloc.dart
      features/
        auth/
          login_screen.dart
          register_screen.dart        ← email + пароль + имя
        onboarding/
          onboarding_screen.dart      ← чеклист для новичка
        search/
          search_profile_screen.dart
        tenders/
          tender_list_screen.dart     ← лента тендеров
          tender_detail_screen.dart   ← детали + AI оценка
        notifications/
          notification_settings_screen.dart
        subscription/
          paywall_screen.dart
        profile/
          profile_screen.dart
      main.dart
```

---

## База данных

```sql
CREATE TABLE users (
    id UUID PRIMARY KEY,
    email VARCHAR(255) UNIQUE NOT NULL,
    password_hash VARCHAR(255) NOT NULL,
    name VARCHAR(100),                    -- имя пользователя
    subscription_type VARCHAR(20) DEFAULT 'free',
    subscription_expires_at TIMESTAMP,
    firebase_token VARCHAR(500),
    -- настройки уведомлений
    notifications_enabled BOOLEAN DEFAULT TRUE,
    notification_mode VARCHAR(20) DEFAULT 'instant', -- instant, daily_digest
    notification_min_budget DECIMAL DEFAULT 0,       -- минимальный бюджет для уведомления
    created_at TIMESTAMP DEFAULT NOW()
);

CREATE TABLE search_profiles (
    id UUID PRIMARY KEY,
    user_id UUID REFERENCES users(id),
    raw_query TEXT NOT NULL,
    parsed_params JSONB NOT NULL,
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT NOW()
);

CREATE TABLE tenders (
    id UUID PRIMARY KEY,
    external_id VARCHAR(100) UNIQUE NOT NULL,
    title TEXT NOT NULL,
    tender_type VARCHAR(50),              -- auction, quotation_request, competition
    budget DECIMAL,
    deadline TIMESTAMP,
    customer_name VARCHAR(500),
    region_code VARCHAR(10),
    okpd_codes VARCHAR(500)[],
    url TEXT NOT NULL,
    published_at TIMESTAMP,
    raw_data JSONB
);

CREATE TABLE tender_scores (
    id UUID PRIMARY KEY,
    tender_id UUID REFERENCES tenders(id),
    profitability VARCHAR(10),
    competition VARCHAR(10),
    win_chance VARCHAR(10),
    reasoning TEXT,
    created_at TIMESTAMP DEFAULT NOW()
);

CREATE TABLE alerts (
    id UUID PRIMARY KEY,
    user_id UUID REFERENCES users(id),
    tender_id UUID REFERENCES tenders(id),
    sent_at TIMESTAMP DEFAULT NOW()
);

CREATE TABLE payments (
    id UUID PRIMARY KEY,
    user_id UUID REFERENCES users(id),
    amount DECIMAL NOT NULL,
    status VARCHAR(20),
    yukassa_payment_id VARCHAR(100),
    created_at TIMESTAMP DEFAULT NOW()
);
```

---

## API эндпоинты

```
AUTH
POST /api/auth/register          — email + пароль + имя
POST /api/auth/login
POST /api/auth/refresh

ПРОФИЛИ ПОИСКА
GET  /api/search-profiles
POST /api/search-profiles
PUT  /api/search-profiles/{id}
DEL  /api/search-profiles/{id}

ТЕНДЕРЫ
GET  /api/tenders                — лента тендеров для пользователя
GET  /api/tenders/{id}           — детали тендера с AI оценкой
POST /api/tenders/search         — ручной поиск

УВЕДОМЛЕНИЯ
GET  /api/notifications/settings
PUT  /api/notifications/settings
POST /api/notifications/token    — сохранить Firebase токен устройства

ПОДПИСКА
POST /api/payments/create
POST /api/payments/webhook
GET  /api/subscription/status
```

---

## GPT промпт — парсинг запроса пользователя

```
Ты помощник для поиска госзакупок в России по 44-ФЗ и 223-ФЗ.
Пользователь описывает что хочет найти на естественном языке.
Извлеки параметры поиска.

Коды регионов: Москва=77, СПб=78, МО=50, Екатеринбург=66,
Новосибирск=54, Казань=16, Краснодар=23, Ростов=61

Основные коды ОКПД2:
62.01 — разработка ПО
62.02 — IT консалтинг
81.21 — уборка зданий
43 — строительные работы
71 — архитектура и инжиниринг
85 — образование
86 — здравоохранение
55 — услуги по проживанию
56 — общественное питание

Верни ТОЛЬКО валидный JSON без лишнего текста:
{
  "keywords": ["ключевое слово"],
  "regionCodes": ["77"],
  "priceFrom": null,
  "priceTo": null,
  "okpdCodes": ["62.01"]
}
```

---

## GPT промпт — оценка тендера

```
Ты эксперт по госзакупкам в России.
Оцени тендер для малого бизнеса.

Тендер:
- Название: {title}
- Бюджет: {budget} руб
- Заказчик: {customer}
- Регион: {region}
- Дедлайн: {deadline}
- Среднее участников в похожих: {avg_participants}
- Средний процент снижения цены: {avg_price_drop}%

Верни ТОЛЬКО валидный JSON:
{
  "profitability": "high|medium|low",
  "competition": "high|medium|low",
  "win_chance": "high|medium|low",
  "reasoning": "2-3 предложения на русском почему стоит или не стоит участвовать"
}
```

---

## Hangfire Job — ежедневный мониторинг (8:00)

```csharp
[AutomaticRetry(Attempts = 3)]
public async Task DailyMonitoringJob()
{
    var profiles = await _db.SearchProfiles
        .Include(p => p.User)
        .Where(p => p.IsActive)
        .ToListAsync();

    foreach (var profile in profiles)
    {
        // 1. Запрос к API закупок
        var tenders = await _zakupkiClient
            .SearchAsync(profile.ParsedParams);

        // 2. Фильтруем уже отправленные
        var newTenders = tenders
            .Where(t => !_db.Alerts.Any(a =>
                a.UserId == profile.UserId &&
                a.TenderId == t.Id))
            .ToList();

        // 3. AI оценка только для Pro
        if (profile.User.SubscriptionType == "pro")
        {
            foreach (var tender in newTenders)
                await _gptService.ScoreTenderAsync(tender);
        }

        // 4. Push уведомление
        if (newTenders.Any())
        {
            await _notificationService.SendPushAsync(
                profile.User.FirebaseToken,
                $"Найдено {newTenders.Count} новых тендеров",
                newTenders.First().Title
            );
        }

        // 5. Сохраняем алерты
        _db.Alerts.AddRange(newTenders.Select(t => new Alert
        {
            UserId = profile.UserId,
            TenderId = t.Id
        }));
    }

    await _db.SaveChangesAsync();
}
```

---

## Freemium модель

| Функция | Free | Pro (699 руб/мес) |
|---------|------|-------------------|
| Профилей поиска | 1 | 10 |
| Уведомлений в день | 3 | Неограниченно |
| AI оценка тендеров | ❌ | ✅ |
| История тендеров | 7 дней | 90 дней |
| Регионов | 1 | Все |

---

## Этапы разработки

### ЭТАП 1 — Бэкенд ядро (Дни 1-3)
- [x] Создать ASP.NET Core решение с N-Layer архитектурой (API, Core, Infrastructure)
- [x] Настроить PostgreSQL + EF Core + миграции (таблицы Users, Tenders)
- [x] Модель User, IUserRepository, UserRepository
- [x] AuthService (Register, Login) с BCrypt хешированием паролей
- [x] JWT генерация токенов (GenerateToken в AuthService)
- [x] AuthController (POST register, POST login) — возвращает JWT + UserDTO
- [x] Зарегистрировать все сервисы в DI (Program.cs)
- [x] Настроить JWT аутентификацию в Program.cs (middleware)
- [x] DTO: UserDTO (без пароля), AuthResult (токен + юзер)
- [x] Модель Tender + миграция
- [ ] Создать остальные модели (SearchProfile, TenderScore, Alert, Payment)
- [x] Изучить источники данных zakupki.gov.ru — используем RSS-фид (не FTP/API)
- [~] Написать RssParser (парсер RSS-фида zakupki.gov.ru) — HTTP-запрос работает, XML парсинг через XDocument начат, маппинг на Tender в процессе
- [ ] Распарсить HTML из `<description>` (цена, название объекта, этап) — Regex или HtmlAgilityPack
- [ ] Сохранение распарсенных тендеров в БД (через AppDbContext)
- [ ] Перевести парсер на Hangfire (фоновая задача раз в 3 минуты)

### ЭТАП 2 — GPT интеграция (День 4)
- [ ] Подключить OpenAI SDK для .NET
- [ ] Написать GptService.ParseQueryAsync
- [ ] Написать GptService.ScoreTenderAsync
- [ ] Протестировать промпты на 5-10 реальных примерах

### ЭТАП 3 — Auth + REST API (Дни 5-6)
- [ ] JWT авторизация (refresh token)
- [ ] Все контроллеры из списка эндпоинтов выше
- [ ] Middleware для обработки ошибок
- [ ] Проверить через Postman

### ЭТАП 4 — Мониторинг (День 7)
- [ ] Настроить Hangfire + dashboard
- [ ] Написать DailyMonitoringJob
- [ ] Настроить Firebase Cloud Messaging
- [ ] Протестировать полный цикл: профиль → job → push

### ЭТАП 5 — Flutter приложение (Дни 8-14)
- [ ] Создать Flutter проект, настроить зависимости
- [ ] API client (dio + interceptors для JWT)
- [ ] Auth: экран регистрации (email + пароль + имя), экран логина
- [ ] Онбординг для новичков — чеклист с шагами:
  - Открыть ИП/ООО
  - Получить ЭЦП
  - Зарегистрироваться в ЕИС
  - Пройти аккредитацию на ЭТП
  - Найти первый тендер (кнопка ведёт в приложение)
- [ ] Search profile: экран создания профиля поиска (текстовое поле + GPT)
- [ ] Tender list: лента тендеров с карточками
  - Тип тендера (🔨 Аукцион / 📋 Котировки)
  - Название, бюджет, дедлайн, заказчик
  - AI оценка для Pro (выгода/конкуренция/шанс)
- [ ] Tender detail: детальный экран тендера + кнопка "Открыть на zakupki.gov.ru"
- [ ] Notification settings экран:
  - Включить/выключить уведомления
  - Режим: сразу / сводка раз в день утром
  - Минимальный бюджет для уведомления
- [ ] Push уведомления через Firebase
- [ ] Paywall экран

### ЭТАП 6 — Оплата (Дни 15-16)
- [ ] Зарегистрироваться в ЮKassa
- [ ] PaymentController + webhook
- [ ] Логика Pro фич (проверка подписки в middleware)
- [ ] Экран управления подпиской во Flutter

### ЭТАП 7 — Деплой (Дни 17-21)
- [ ] Задеплоить бэкенд на Railway
- [ ] Настроить переменные окружения
- [ ] Собрать Flutter в release APK
- [ ] Опубликовать в Google Play (internal testing сначала)
- [ ] Протестировать полный flow от регистрации до оплаты

---

## UX Flow — как пользователь движется по приложению

```
НОВЫЙ ПОЛЬЗОВАТЕЛЬ:
Установил приложение
  → Экран регистрации (email + пароль + имя)
  → Онбординг — чеклист "Готов ли ты к тендерам?"
    Если галочек нет → объясняем шаги
    Если всё готово → переходим к настройке поиска
  → Экран создания профиля поиска
    "Опиши что ищешь" → GPT парсит → сохраняем
  → Главный экран с лентой тендеров

ЕЖЕДНЕВНО:
8:00 — Hangfire запускает мониторинг
  → Находит новые тендеры под профиль
  → Если notifications_enabled → шлёт push
  → Пользователь тапает → открывается тендер

ПРОСМОТР ТЕНДЕРА (Free):
  - Название, бюджет, дедлайн, заказчик, тип
  - Кнопка "Открыть на zakupki.gov.ru"
  - Блок AI оценки закрыт → "Upgrade to Pro"

ПРОСМОТР ТЕНДЕРА (Pro):
  - Всё то же самое
  - AI оценка открыта: выгода / конкуренция / шанс победы
  - Объяснение от GPT почему стоит или не стоит участвовать
```

---

## Настройки уведомлений (экран в приложении)

```
🔔 Уведомления
  ○ Включены / Выключены

📅 Когда присылать
  ○ Сразу как появился тендер
  ○ Раз в день утром (сводка за день)

💰 Минимальный бюджет
  Присылать только если бюджет от [_____] руб
  (по умолчанию 0 — присылать все)
```

---



**Источник данных — RSS-фид zakupki.gov.ru:**
- URL: `https://zakupki.gov.ru/epz/order/extendedsearch/rss.html` (можно добавлять параметры фильтрации в URL)
- Архитектура: один парсер на весь сервер качает ВСЕ тендеры без фильтров → сохраняет в БД → пользователи получают отфильтрованные данные через API (фильтрация на сервере, не на клиенте!)
- Клиент — только "экран", никаких данных тендеров на клиенте не хранится
- RSS отдаёт: `<title>` (тип + номер), `<link>`, `<pubDate>`, `<author>` (заказчик) — легко парсить
- Цена, название объекта, этап — спрятаны внутри HTML в `<description>`, нужен отдельный парсинг (Regex или HtmlAgilityPack)
- Дедлайн подачи заявок в RSS нет — нужно парсить страницу тендера отдельно (или добавить позже)
- Интервал опроса: раз в 3 минуты (один запрос — zakupki.gov.ru не заметит)
- Размер БД: ~5 МБ/день, ~1.5 ГБ/год — PostgreSQL легко справится
- Для локальной разработки (VPN блокирует доступ к сайту): используется `test_rss.xml` + `File.ReadAllTextAsync`

**GPT стоимость:**
- Free пользователи — без AI оценки
- Кэшируй TenderScore — не оценивай один тендер дважды
- Используй gpt-4o-mini для оценки (дешевле в 10 раз)

**Если RSS zakupki.gov.ru не работает:**
- Fallback: парсинг HTML zakupki.gov.ru через HtmlAgilityPack

**Если ЮKassa сложная:**
- Первые 10 клиентов можно принимать оплату вручную (перевод на карту)

---

## Метрики успеха

```
10  платящих = валидация идеи, продолжаем
50  платящих = 35,000 руб/мес, масштабируем
150 платящих = 100,000+ руб/мес, цель достигнута
```

---

## Первые пользователи (делай параллельно с разработкой)

После ЭТАПА 4 когда бэкенд работает:
1. Найди чаты тендерщиков в Telegram (поиск: "госзакупки", "тендеры 44-ФЗ")
2. Напиши: "Делаю мобильное приложение для мониторинга тендеров с AI оценкой. Кто хочет потестировать бесплатно?"
3. Собери первых 10-20 бета-тестеров
4. Их фидбек → правки → публикация в Google Play

---

## Архитектура — как всё связано

```
Зависимости проектов:
  API → Core           (API использует модели и сервисы из Core)
  API → Infrastructure (API регистрирует реализации из Infrastructure)
  Infrastructure → Core (Infrastructure реализует интерфейсы из Core)
  Core → никого        (Core — фундамент, не зависит ни от кого)

Поток запроса (пример: регистрация):
  Flutter → HTTP POST /api/auth/register
    → AuthController (API)
      → AuthService (Core) — создаёт User
        → IUserRepository.Add() (Core интерфейс)
          → UserRepository.Add() (Infrastructure) — сохраняет в PostgreSQL через AppDbContext
    ← JSON ответ с данными пользователя

Dependency Injection (Program.cs связывает всё):
  IUserRepository → UserRepository
  AuthService → получает IUserRepository через конструктор
  AuthController → получает AuthService через конструктор
```

---

## Технические заметки

- **Runtime:** .NET 10 (net10.0) — в .csproj добавлен `AllowMissingPrunePackageData` для обхода бага
- **БД:** PostgreSQL локально, база `tenderai`, пользователь `postgres`
- **Строка подключения:** в `TenderAI.API/appsettings.json` → `ConnectionStrings.DefaultConnection`
- **NuGet-пакеты установлены:**
  - `Npgsql.EntityFrameworkCore.PostgreSQL` (в Infrastructure)
  - `Microsoft.EntityFrameworkCore.Design` (в API)
  - `Microsoft.AspNetCore.Authentication.JwtBearer` (в API)
  - `BCrypt.Net-Next` (в Core)
  - `System.IdentityModel.Tokens.Jwt` (в Core)
  - `Microsoft.Extensions.Configuration.Abstractions` (в Core)
- **Инструменты:** `dotnet-ef` установлен глобально, PATH прописан в `~/.zshrc`
- **Паттерны:** N-Layer (бэкенд), BLoC (Flutter, на будущее)
- **Auth:** BCrypt для хеширования паролей, JWT токены (1 час жизни), секрет в appsettings.json
- **Старый проект `TenderAI/`** в корне — мусор от первоначального создания, можно удалить
