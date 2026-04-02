using TenderAI.Core.Entities;
using TenderAI.Core.Interfaces;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;

namespace TenderAI.Core.Services
{
    public class GptService
    {
        public readonly IConfiguration _configuration;        
        public GptService(IConfiguration configuration)
        {
            _configuration = configuration;
        }
        public async Task<string?> ParseQuery(string rawQuery)
        {
            var client = new OpenAIClient(_configuration["OpenAI:ApiKey"]);
            var chat = client.GetChatClient("gpt-4o-mini");
            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("""    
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
    """),
    new UserChatMessage(rawQuery)
            };
    var response = await chat.CompleteChatAsync(messages);
            return """{"keywords": ["тест"], "regionCodes": [], "priceFrom": null, "priceTo": null, "okpdCodes": []}""";
        }
    }
}