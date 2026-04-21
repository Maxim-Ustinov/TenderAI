using Microsoft.EntityFrameworkCore;
using TenderAI.Infrastructure.Database;
using TenderAI.Core.Interfaces;
using TenderAI.Core.Services;
using TenderAI.Infrastructure.Repositories;
using TenderAI.Infrastructure.Jobs;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using TenderAI.Infrastructure.ExternalServices;
using Hangfire.PostgreSql;
using Hangfire;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddHangfire(config => config.UsePostgreSqlStorage(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddHangfireServer();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<Parser>();
builder.Services.AddScoped<ISearchRepository, SearchRepository>();
builder.Services.AddScoped<SearchProfileService>();
builder.Services.AddScoped<GptService>();
builder.Services.AddScoped<ITenderRepository, TenderRepository>();
builder.Services.AddScoped<TenderService>();
builder.Services.AddScoped<NotificationJob>();
builder.Services.AddScoped<ScoringJob>();
builder.Services.AddScoped<IAlertRepository, AlertRepository>();
builder.Services.AddScoped<IScoreRepository, ScoreRepository>();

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
});

builder.Services.AddControllers();
var app = builder.Build();
app.MapHangfireDashboard();
RecurringJob.AddOrUpdate<Parser>("rss-parser", parser => parser.UnParse(), "*/3 * * * *");
RecurringJob.AddOrUpdate<NotificationJob>("notifications", alerts => alerts.Run(), "*/5 * * * *");
RecurringJob.AddOrUpdate<ScoringJob>("scoring", score => score.Run(), "*/10 * * * *");


app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

/*       ВАЖНО 
         ПЕРЕД ДЕПЛОЕМ ОГРАДИТЬ HANGFIRE DASHBOARD

  app.MapHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireLocalhostAuthFilter() }  // см. ниже
});
*/
