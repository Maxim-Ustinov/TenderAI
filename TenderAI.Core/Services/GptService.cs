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
        private class GptChatResponse
        {
            public string Reply { get; set; } = string.Empty;
            public string Action { get; set; } = string.Empty;
            public ParsedSearchParams? NewFilters { get; set; }
        }
        private class PersonalScoreBatchResponse
        {
            public List<PersonalScoreDTO> Scores { get; set; } = new();
        }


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
                "profitability": <число от 0 до 100>,
                "competition": <число от 0 до 100>,
                "description": "2-3 предложения на русском почему стоит или не стоит участвовать"

                Шкала Profitability:
                0-30 — невыгодно (низкая маржа, кабальные условия)
                30-60 — средне
                60-80 — стоит участвовать
                80-100 — отличный тендер

               Шкала Competition:
               0-30 — мало конкурентов, специфическая ниша
               30-60 — обычная конкуренция
               60-100 — высокая конкуренция, демпинг почти гарантирован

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

        public async Task<ChatActionResult?> ChatReply(SearchProfile profile, List<ChatMessageDTO> history, string userMessage)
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

            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };

            await _semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(CHAT_MODEL);
                var response = await chat.CompleteChatAsync(messages, options);
                var json = response.Value.Content[0].Text;

                var parsed = JsonSerializer.Deserialize<GptChatResponse>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (parsed == null) return null;

                var profileUpdated = parsed.Action == "updateFilters" && parsed.NewFilters != null;

                return new ChatActionResult
                {
                    Reply = parsed.Reply,
                    ProfileUpdated = profileUpdated,
                    NewFilters = profileUpdated ? parsed.NewFilters : null
                };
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

        public async Task<List<PersonalScoreDTO>?> ScorePersonalBatch(
    SearchProfile profile,
    List<ChatMessageDTO> history,
    List<Tender> tenders)
        {
            if (!tenders.Any()) return new List<PersonalScoreDTO>();

            var messages = new List<ChatMessage>();
            messages.Add(new SystemChatMessage(BuildPersonalScoreSystemPrompt()));

            foreach (var item in history.TakeLast(20))
            {
                if (item.Role == "user")
                    messages.Add(new UserChatMessage(item.Content));
                else if (item.Role == "assistant")
                    messages.Add(new AssistantChatMessage(item.Content));
            }

            var tendersJson = JsonSerializer.Serialize(tenders.Select(t => new
            {
                tenderId = t.Id,
                title = t.Title,
                price = t.ContractPrice?.StartPrice,
                customer = t.Customer?.Organization,
                region = t.RegionCode,
                stage = t.Stage,
                deadline = t.TenderProcedure?.ApplicationDeadline
            }));

            messages.Add(new UserChatMessage($"Оцени эти тендеры:\n{tendersJson}"));

            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };

            await _semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(CHAT_MODEL);
                var response = await chat.CompleteChatAsync(messages, options);
                var json = response.Value.Content[0].Text;

                var parsed = JsonSerializer.Deserialize<PersonalScoreBatchResponse>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                return parsed?.Scores;
            }
            catch (Exception e)
            {
                Console.WriteLine($"ScorePersonalBatch failed: {e.Message}");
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
            return $$"""
    Ты ассистент по настройке фильтров поиска госзакупок в приложении TenderAI.
    Помогаешь пользователю уточнять, какие тендеры показывать в его ленте.

    Текущие фильтры профиля "{{profile.Name ?? "без имени"}}":
    {{profile.ParsedParams ?? "пусто"}}

    ВСЕГДА возвращай ТОЛЬКО валидный JSON в формате:
    {
      "reply": "<твой ответ пользователю на русском, 1-3 предложения>",
      "action": "answer" | "updateFilters",
      "newFilters": null | { ... }
    }

    Правила выбора action:

    action = "updateFilters" — если пользователь явно просит изменить фильтры,
    показать другие тендеры, поменять тему поиска. Примеры:
    - "покажи металлургию"
    - "только из Москвы"
    - "цена от 1 до 5 миллионов"
    - "только лучшие" / "только выгодные" → minProfitability = 70
    - "огонь / золотые" → minProfitability = 80
    - "включи всё" / "сбрось фильтры" → пустые массивы и null

    action = "answer" — если пользователь задаёт вопрос, общается, просит совет,
    описывает свой бизнес без явной просьбы менять ленту. В этом случае newFilters = null.

    Когда action = "updateFilters", newFilters содержит ПОЛНОЕ состояние фильтров
    (не дельту). Возьми текущие фильтры профиля как базу:
    - поля, которые пользователь явно изменил → используй новые значения
    - поля, не упомянутые в этом сообщении → сохрани текущие значения

    Если пользователь сменил тему поиска (было "сельхоз", стал просить "металлургию") —
    замени keywords полностью, остальные поля сохрани.

    Формат newFilters:
    {
      "keywords": ["<строка>"],
      "regionCodes": ["77"],
      "stage": [],
      "lawType": [],
      "minProfitability": null,
      "priceFrom": null,
      "priceTo": null
    }

    Коды регионов: Москва=77, СПб=78, МО=50, Екатеринбург=66,
    Новосибирск=54, Казань=16, Краснодар=23, Ростов=61.
    LawType: "44-ФЗ" или "223-ФЗ".
    minProfitability: число 0-100 или null (без фильтра).

    Не отвечай на вопросы вне темы госзакупок — вежливо возвращай к теме (action="answer").
    Никогда не возвращай текст вне JSON.
    """;
        }

        private static string BuildPersonalScoreSystemPrompt()
        {
            return """
    Ты оцениваешь персональный шанс пользователя выиграть госзакупки на платформе TenderAI.

    Для каждого тендера выдай WinChance — число 0-100:
    0-30 — практически нет шансов (бюджет/регион/специфика не подходят пользователю)
    30-60 — есть шанс при определённых усилиях
    60-80 — хороший шанс
    80-100 — почти гарантированно выиграет

    Учитывай контекст пользователя из истории чата: кто он, какой бюджет,
    опыт, специализация, регион. Если контекста мало — оценивай консервативно
    (около 50), в reasoning указывай "недостаточно данных".

    Верни ТОЛЬКО валидный JSON в формате:
    {
      "scores": [
        { "tenderId": "<guid>", "winChance": <0-100>, "reasoning": "1-2 предложения" }
      ]
    }

    Включи ВСЕ переданные тендеры, ничего не пропускай.
    tenderId копируй из входных данных дословно.
    """;
        }


        private static string BuildApplySystemPrompt()
        {
            return """
    На основе диалога с пользователем извлеки параметры поиска госзакупок.

    Коды регионов: Москва=77, СПб=78, МО=50, Екатеринбург=66,
    Новосибирск=54, Казань=16, Краснодар=23, Ростов=61

    minProfitability — если пользователь явно просит "выгодные" / "топ" / "только лучшие" —
    поставь 70. Если "огонь / золото / суперские" — 80. Если просто "получше" — 50.
    Если ничего такого не сказал — null.
  

    Верни ТОЛЬКО валидный JSON в формате:
    {
      "keywords": [],
      "regionCodes": [],
      "stage": [],
      "lawType": [],
      "minProfitability": <число от 0 до 100, или null если не упомянуто,
      "priceFrom": null,
      "priceTo": null
    }

    Если параметр не упомянут в диалоге — оставь пустым/null.
    """;
        }
    }
}
