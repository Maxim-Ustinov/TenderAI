using TenderAI.Core.Entities;
using OpenAI;
using OpenAI.Chat;
using System.Text.Json;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public class GptService
    {
        private static readonly SemaphoreSlim _semaphore = new(20);
        private readonly OpenAIClient _client;
        private const string CHAT_MODEL = "gpt-4o-mini";
        public GptService(OpenAIClient client)
        {
            _client = client;
        }
        public async Task<string?> ParseQuery(string rawQuery)
        {
            var chat = _client.GetChatClient(CHAT_MODEL);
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
            // var response = await chat.CompleteChatAsync(messages);
            return """{"keywords": ["тест"], "regionCodes": [], "priceFrom": null, "priceTo": null, "okpdCodes": []}""";
        }
        public async Task<TenderScore?> ScoreTender(Tender score)
        {
            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };
            var userMessage = $"""
            Название: {score.Title}
            Регион: {score.RegionCode}
            """;
            var chat = _client.GetChatClient(CHAT_MODEL);
            var messages = new List<ChatMessage>
            {
                new SystemChatMessage (""" 
                Ты эксперт по госзакупкам в России.
                Оцени тендер для малого бизнеса.
                Верни ТОЛЬКО валидный JSON в формате:
                {
                "profitability": "high|medium|low",
                "competition": "high|medium|low",
                "winChance": "high|medium|low",
                "reasoning": "2-3 предложения на русском почему стоит или не стоит участвовать"
                }
   """),
   new UserChatMessage(userMessage)
            };
            await _semaphore.WaitAsync();
            try
            {
                var response = await chat.CompleteChatAsync(messages, options);
                var json = response.Value.Content[0].Text;
                var tenderScore = JsonSerializer.Deserialize<TenderScore>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (tenderScore == null) return null;
                tenderScore.Id = Guid.NewGuid();
                tenderScore.TenderId = score.Id;
                tenderScore.CreatedAt = DateTime.UtcNow;
                return tenderScore;
            }
            catch (Exception e)
            {
                Console.WriteLine($"GPT scoring failed: {e.Message}");
                return null;
            }
            finally
            {
                _semaphore.Release();
            }
        }
        public async Task<string?> ChatReply(SearchProfile profile, List<ChatMessageDTO> history, string userMessage)
        {
            var messages = new List<ChatMessage>();
            messages.Add(new SystemChatMessage(BuildChatSystemPrompt(profile)));
            foreach (var item in history.TakeLast(20))
            {
                if (item.Role == "user")
                    messages.Add(new UserChatMessage(item.Content));
                else if (item.Role == "assistant")
                    messages.Add(new AssistantChatMessage(item.Content));
            }

            messages.Add(new UserChatMessage(userMessage));
            
            await _semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(CHAT_MODEL);
                var response = await chat.CompleteChatAsync(messages);
                return response.Value.Content[0].Text;
            }
            catch (Exception e)
            {
                Console.WriteLine($"ChatReply failed: {e.Message}");
                return null;
            }
            finally
            {
                _semaphore.Release();
            }

        }
        public async Task<string?> ApplyChatToProfile(SearchProfile profile, List<ChatMessageDTO> history)
        {
            var messages = new List<ChatMessage>();
            messages.Add(new SystemChatMessage(BuildApplySystemPrompt()));

            foreach (var item in history.TakeLast(20))
            {
                if (item.Role == "user")
                    messages.Add(new UserChatMessage(item.Content));
                else if (item.Role == "assistant")
                    messages.Add(new AssistantChatMessage(item.Content));
            }

            messages.Add(new UserChatMessage(
                "На основе этого диалога верни JSON с параметрами поиска."));

            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };
            await _semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(CHAT_MODEL);
                var response = await chat.CompleteChatAsync(messages, options);
                return response.Value.Content[0].Text;
            }
            catch (Exception e)
            {
                Console.WriteLine($"ApplyChatToProfile failed: {e.Message}");
                return null;
            }
            finally
            {
                _semaphore.Release();
            }
        }
        private static string BuildChatSystemPrompt(SearchProfile profile)
        {
            return $"""
           Ты помощник для настройки фильтров поиска госзакупок на платформе TenderAI.

           Текущие настройки профиля "{profile.Name ?? "без имени"}":
           {profile.ParsedParams ?? "пусто"}

           Помогай пользователю уточнить фильтры: задавай наводящие вопросы,
           предлагай варианты регионов, ценовых диапазонов, типов работ.

           Отвечай кратко, по делу. Не более 2-3 предложений.
           Не отвечай на вопросы вне темы госзакупок — вежливо возвращай к теме.
           """;

        }
        private static string BuildApplySystemPrompt()
        {
            return """
    На основе диалога с пользователем извлеки параметры поиска госзакупок.

    Коды регионов: Москва=77, СПб=78, МО=50, Екатеринбург=66,
    Новосибирск=54, Казань=16, Краснодар=23, Ростов=61

    Верни ТОЛЬКО валидный JSON в формате:
    {
      "keywords": [],
      "regionCodes": [],
      "stage": [],
      "lawType": [],
      "minProfitability": null,
      "priceFrom": null,
      "priceTo": null
    }

    Если параметр не упомянут в диалоге — оставь пустым/null.
    """;
        }        
    }
}
