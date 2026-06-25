using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using TenderAI.API.Auth;
using TenderAI.Infrastructure.Database;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Services;
using TenderAI.Infrastructure.Repositories;
using TenderAI.Infrastructure.Jobs;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;
using TenderAI.Infrastructure.Services;
using TenderAI.Infrastructure.Storage;
using TenderAI.Infrastructure.ExternalServices.Yookassa;
using TenderAI.Core.Options;
using Hangfire.PostgreSql;
using Hangfire;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using System.Net.Http.Headers;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT") ?? "5033";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddOpenApi();
builder.Services.AddHttpClient<OpenAiChatCompletionClient>((sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var apiKey = NormalizeOpenAiApiKey(config["OpenAI:ApiKey"]);
    if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "SET_IN_USER_SECRETS")
        throw new InvalidOperationException("OpenAI:ApiKey is not configured");

    client.BaseAddress = new Uri(NormalizeOpenAiBaseUrl(config["OpenAI:BaseUrl"]));
    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", apiKey);
    client.Timeout = TimeSpan.FromSeconds(120);
});

static string NormalizeOpenAiApiKey(string? value)
{
    return (value ?? "")
        .Trim()
        .Replace("\r", "")
        .Replace("\n", "")
        .Replace("\0", "");
}

static string NormalizeOpenAiBaseUrl(string? value)
{
    var baseUrl = string.IsNullOrWhiteSpace(value)
        ? "https://api.openai.com/v1"
        : value.Trim();

    return baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/";
}

string connectionString;

var dbUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
if (!string.IsNullOrEmpty(dbUrl) && dbUrl.StartsWith("postgres"))
{
    // Railway DATABASE_URL: postgres://user:pass@host:port/db → распарсить
    var uri = new Uri(dbUrl);
    var userInfo = uri.UserInfo.Split(':');
    connectionString = $"Host={uri.Host};Port={uri.Port};" +
                       $"Database={uri.AbsolutePath.TrimStart('/')};" +
                       $"Username={userInfo[0]};Password={userInfo[1]};" +
                       $"SSL Mode=Require;Trust Server Certificate=true";
}
else if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PGHOST")))
{
    // Railway отдельные PG_* переменные
    connectionString = $"Host={Environment.GetEnvironmentVariable("PGHOST")};" +
                       $"Port={Environment.GetEnvironmentVariable("PGPORT")};" +
                       $"Database={Environment.GetEnvironmentVariable("PGDATABASE")};" +
                       $"Username={Environment.GetEnvironmentVariable("PGUSER")};" +
                       $"Password={Environment.GetEnvironmentVariable("PGPASSWORD")};" +
                       $"SSL Mode=Require;Trust Server Certificate=true";
}
else
{
    // Локалка: из user-secrets / appsettings
    connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string not configured");
}


builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddMemoryCache();
builder.Services.Configure<BillingOptions>(builder.Configuration.GetSection("Billing"));
builder.Services.Configure<YookassaOptions>(builder.Configuration.GetSection("Yookassa"));
builder.Services.AddHangfire(config => config.UsePostgreSqlStorage(connectionString));
builder.Services.AddHangfireServer();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ISearchRepository, SearchRepository>();
builder.Services.AddScoped<SearchProfileService>();
builder.Services.AddScoped<TenderAnalysisGptService>();
builder.Services.AddScoped<TenderChatGptService>();
builder.Services.AddScoped<CustomerAiSummaryGptService>();
builder.Services.AddScoped<GptService>();
builder.Services.AddScoped<ITenderRepository, TenderRepository>();
builder.Services.AddScoped<TenderService>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddHttpClient<IYookassaClient, YookassaClient>();
builder.Services.AddScoped<NotificationJob>();
builder.Services.AddScoped<IAlertRepository, AlertRepository>();
builder.Services.AddScoped<IScoreRepository, ScoreRepository>();
builder.Services.AddScoped<GoszakupkiParser>();
builder.Services.AddScoped<GoszakupkiSearchCardParser>();
builder.Services.AddScoped<CustomerOrganizationParser>();
builder.Services.AddScoped<Contracts44ListParser>();
builder.Services.AddScoped<Contracts223ListParser>();
builder.Services.AddScoped<Contract44DetailParser>();
builder.Services.AddScoped<Contract223DetailParser>();
builder.Services.AddScoped<ProtocolParticipantsParser>();
builder.Services.AddSingleton<IRawHtmlStore, FileRawHtmlStore>();
builder.Services.AddSingleton<IParserHealthMonitor, ParserHealthMonitor>();
builder.Services.AddSingleton<IParserHtmlSnapshotStore, FileParserHtmlSnapshotStore>();
builder.Services.AddSingleton<IPushSender, PushSender>();
builder.Services.AddScoped<ISavedRepository, SavedRepository>();
builder.Services.AddScoped<SavedService>();
builder.Services.AddScoped<IPersonalScoreRepository, PersonalScoreRepository>();
builder.Services.AddScoped<IEmailVerificationCodeRepository, EmailVerificationCodeRepository>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IAttachmentStorage, S3AttachmentStorage>();
builder.Services.AddSingleton<IDocumentTextExtractor, DocumentTextExtractor>();
builder.Services.AddScoped<ITokenUsageTracker, TokenUsageTracker>();
builder.Services.AddHttpClient<IDocumentDownloader, DocumentDownloader>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(2);
    client.DefaultRequestHeaders.Add("User-Agent",
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36");
});
builder.Services.AddScoped<EmailVerificationService>();
builder.Services.AddScoped<EmailCodeCleanupJob>();
builder.Services.AddHttpClient<ICaptchaValidator, CloudflareTurnstileValidator>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient<SearchPagesJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("chat", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 0;
    });
    options.AddPolicy("auth", httpContext =>
    RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    // 5 принудительных переанализов в сутки на юзера — защита от спама дорогими GPT-вызовами.
    // Партиция по userId из JWT (фолбэк на IP для незалогиненных, хотя endpoint защищён [Authorize]).
    options.AddPolicy("reanalysis", httpContext =>
    RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? httpContext.Connection.RemoteIpAddress?.ToString()
                     ?? "anon",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromDays(1),
            QueueLimit = 0
        }));
    options.RejectionStatusCode = 429;
});

builder.Services.AddHttpClient<HtmlParseJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<DeepAnalysisJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<UpdateCheckJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<LotsParseJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<DocumentLinksParseJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<UpsertCustomerJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<CustomerContractsParseJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<ContractDetailParseJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddHttpClient<ProtocolParticipantsJob>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent",
         "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
});
builder.Services.AddScoped<ITenderDocumentRepository, TenderDocumentRepository>();
builder.Services.AddScoped<ICustomerProfileRepository, CustomerProfileRepository>();
builder.Services.AddScoped<IContractRepository, ContractRepository>();
builder.Services.AddScoped<ICustomerProfileStatsRepository, CustomerProfileStatsRepository>();
builder.Services.AddScoped<CustomerAiSummaryService>();
builder.Services.AddScoped<ParserHealthFlushJob>();
builder.Services.AddScoped<ParserHealthAlertJob>();
builder.Services.AddScoped<ParserSnapshotsCleanupJob>();
builder.Services.AddScoped<CustomerAnalysisRequeueService>();
builder.Services.AddScoped<CustomerStatsRecalcJob>();
builder.Services.AddScoped<CustomerAiSummaryJob>();
builder.Services.AddScoped<CustomerContractsRefreshJob>();
builder.Services.AddScoped<CustomerProfileRefreshJob>();
builder.Services.AddScoped<DeepAnalysisEnqueueJob>();
builder.Services.AddScoped<ForceLogoutPushJob>();

builder.Services.AddMemoryCache();
builder.Services.AddScoped<TokenVersionValidator>();

builder.Services.AddAuthentication("Bearer")
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = false,
        ValidateLifetime = true,
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    };

    options.Events = new JwtBearerEvents
    {
        // После стандартной валидации (подпись + lifetime + issuer) сверяем
        // claim "tver" с актуальным User.TokenVersion. Это финальный шаг
        // single-session: токен с устаревшим tver не пропускается дальше,
        // даже если подпись и сроки в порядке.
        OnTokenValidated = async ctx =>
        {
            var validator = ctx.HttpContext.RequestServices
                .GetRequiredService<TokenVersionValidator>();
            await validator.ValidateAsync(ctx);
        },

        // Кастомизируем 401 response, чтобы фронт мог отличить
        // «вас вытеснили» от «токен протух / подпись не та».
        OnChallenge = async ctx =>
        {
            // Прерываем стандартный 401 от middleware — будем писать сами.
            ctx.HandleResponse();

            var failureMessage = ctx.AuthenticateFailure?.Message ?? "";
            var reason = failureMessage switch
            {
                "session_revoked" => "session_revoked",
                "invalid_user" => "invalid_user",
                "invalid_principal" => "invalid_principal",
                _ => "token_invalid"
            };

            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsync($"{{\"reason\":\"{reason}\"}}");
        }
    };
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler =
            System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// Firebase Admin — для отправки push через FCM. Если service-account.json нет
// (dev-машина без ключа / прод не сконфигурён) — push просто отключён, API
// работает дальше. PushSender видит это по FirebaseApp.DefaultInstance == null.
var firebaseCredPath = builder.Configuration["Firebase:ServiceAccountPath"];
if (string.IsNullOrWhiteSpace(firebaseCredPath))
    firebaseCredPath = Path.Combine(builder.Environment.ContentRootPath, "firebase-service-account.json");
if (File.Exists(firebaseCredPath))
{
    // GoogleCredential.FromFile помечен [Obsolete] в свежем Google.Apis.Auth
    // (рекомендуют CredentialFactory), но это канонический способ загрузки
    // для FirebaseAdmin и он полностью рабочий. Подавляем точечно.
#pragma warning disable CS0618
    FirebaseApp.Create(new AppOptions
    {
        Credential = GoogleCredential.FromFile(firebaseCredPath)
    });
#pragma warning restore CS0618
    Console.WriteLine($"Firebase initialized ({firebaseCredPath})");
}
else
{
    Console.WriteLine($"Firebase service account not found at '{firebaseCredPath}' — push notifications disabled");
}

app.MapHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[]
    {
        new HangfireDashboardBasicAuthFilter(
            app.Configuration["Hangfire:DashboardUser"],
            app.Configuration["Hangfire:DashboardPassword"])
    }
});
RecurringJob.RemoveIfExists("rss-parser");
RecurringJob.AddOrUpdate<SearchPagesJob>("search-pages", j => j.Run(), "*/5 * * * *");
RecurringJob.AddOrUpdate<NotificationJob>("notifications", alerts => alerts.Run(), "*/5 * * * *");
// ScoringJob удалён: скоринг теперь делает DeepAnalysisJob (состояние-1, по документам).
// RemoveIfExists чистит старую recurring-задачу из стора Hangfire при старте.
RecurringJob.RemoveIfExists("scoring");
RecurringJob.AddOrUpdate<HtmlParseJob>("html-parse", j => j.Run(), "*/5 * * * *");
RecurringJob.AddOrUpdate<EmailCodeCleanupJob>("email-code-cleanup", j => j.Run(), "*/10 * * * *");
RecurringJob.AddOrUpdate<DeepAnalysisEnqueueJob>("deep-analysis-enqueue", j => j.Run(), "*/30 * * * *");
RecurringJob.AddOrUpdate<UpdateCheckJob>("update-check", j => j.Run(), "0 * * * *");
RecurringJob.AddOrUpdate<LotsParseJob>("lots-parse", j => j.Run(), "*/10 * * * *");
RecurringJob.AddOrUpdate<DocumentLinksParseJob>("document-links", j => j.Run(), "*/10 * * * *");
RecurringJob.AddOrUpdate<ParserHealthFlushJob>("parser-health-flush", j => j.Run(), "*/5 * * * *");
RecurringJob.AddOrUpdate<ParserHealthAlertJob>("parser-health-alert", j => j.Run(), "*/5 * * * *");
RecurringJob.AddOrUpdate<ParserSnapshotsCleanupJob>("parser-snapshots-cleanup", j => j.Run(), "0 4 * * *");
RecurringJob.AddOrUpdate<ContractDetailParseJob>("contract-detail-parse", j => j.Run(), "*/10 * * * *");
RecurringJob.AddOrUpdate<ContractDetailParseJob>("contract-procurement-method-backfill", j => j.RunProcurementMethodBackfill(), "*/10 * * * *");
RecurringJob.AddOrUpdate<ProtocolParticipantsJob>("participants-backfill", j => j.Run(), "*/30 * * * *");
RecurringJob.AddOrUpdate<CustomerContractsRefreshJob>("customer-contracts-refresh", j => j.Run(), "0 3 * * *");
RecurringJob.AddOrUpdate<CustomerProfileRefreshJob>("customer-profile-refresh", j => j.Run(), "*/30 * * * *");


app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();

/*       ВАЖНО ПЕРЕД ДЕПЛОЕМ
         - Перенести OpenAI:ApiKey из appsettings.json в env-переменные;
           убедиться, что в appsettings.json нет реального ключа.
         (Hangfire dashboard уже защищён Basic Auth — Hangfire:DashboardUser/Password.)
*/
