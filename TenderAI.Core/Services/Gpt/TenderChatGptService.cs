using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.Constants;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    public class TenderChatGptService
    {
        private readonly OpenAiChatCompletionClient _client;
        private readonly IConfiguration _config;
        private readonly TenderService _tenderService;
        private readonly ILogger<TenderChatGptService> _logger;

        public TenderChatGptService(
            OpenAiChatCompletionClient client,
            IConfiguration config,
            TenderService tenderService,
            ILogger<TenderChatGptService> logger)
        {
            _client = client;
            _config = config;
            _tenderService = tenderService;
            _logger = logger;
        }

        public async Task<ChatActionResult?> ChatReply(
            SearchProfile profile,
            List<ChatMessageDTO> history,
            string userMessage)
        {
            var summary = _tenderService.GetDatabaseSummary();

            var messages = new List<OpenAiChatMessage>
            {
                new("system", BuildChatSystemPrompt(profile, summary))
            };

            foreach (var item in history.TakeLast(20))
            {
                if (item.Role == "user")
                    messages.Add(new OpenAiChatMessage("user", item.Content));
                else if (item.Role == "assistant")
                    messages.Add(new OpenAiChatMessage("assistant", item.Content));
            }

            messages.Add(new OpenAiChatMessage("user", userMessage));

            await GptRuntime.Semaphore.WaitAsync();
            try
            {
                var response = await _client.CompleteJsonAsync(
                    GptRuntime.GetModel(_config, "ChatModel"),
                    messages);
                var json = response.Content;

                var parsed = JsonSerializer.Deserialize<GptChatResponse>(
                    json,
                    GptRuntime.CaseInsensitiveJson);

                if (parsed == null) return null;

                var profileUpdated = parsed.Action == "updateFilters" && parsed.NewFilters != null;

                return new ChatActionResult
                {
                    Reply = parsed.Reply,
                    ProfileUpdated = profileUpdated,
                    NewFilters = profileUpdated ? ToParsedParams(parsed.NewFilters!) : null
                };
            }
            catch (Exception e)
            {
                _logger.LogError(e, "ChatReply failed for profile {ProfileId}", profile.Id);
                return null;
            }
            finally
            {
                GptRuntime.Semaphore.Release();
            }
        }

        public async Task<List<PersonalScoreDTO>?> ScorePersonalBatch(
            SearchProfile profile,
            List<ChatMessageDTO> history,
            List<Tender> tenders)
        {
            if (!tenders.Any()) return new List<PersonalScoreDTO>();

            var messages = new List<OpenAiChatMessage>
            {
                new("system", BuildPersonalScoreSystemPrompt(profile))
            };

            foreach (var item in history.TakeLast(20))
            {
                if (item.Role == "user")
                    messages.Add(new OpenAiChatMessage("user", item.Content));
                else if (item.Role == "assistant")
                    messages.Add(new OpenAiChatMessage("assistant", item.Content));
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

            messages.Add(new OpenAiChatMessage("user", $"Оцени эти тендеры:\n{tendersJson}"));

            await GptRuntime.Semaphore.WaitAsync();
            try
            {
                var response = await _client.CompleteJsonAsync(
                    GptRuntime.GetModel(_config, "PersonalScoreModel"),
                    messages);
                var json = response.Content;

                var parsed = JsonSerializer.Deserialize<PersonalScoreBatchResponse>(
                    json,
                    GptRuntime.CaseInsensitiveJson);

                return parsed?.Scores;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "ScorePersonalBatch failed for profile {ProfileId}", profile.Id);
                return null;
            }
            finally
            {
                GptRuntime.Semaphore.Release();
            }
        }

        private static string BuildChatSystemPrompt(SearchProfile profile, DatabaseSummary summary)
        {
            var sb = new StringBuilder();

            sb.AppendLine("Ты ассистент по настройке фильтров поиска госзакупок в приложении TenderAI.");
            sb.AppendLine("Помогаешь пользователю уточнять, какие тендеры показывать в его ленте.");
            sb.AppendLine();

            sb.AppendLine($"СВОДКА БАЗЫ (актуально на {summary.GeneratedAt:yyyy-MM-dd HH:mm} UTC):");
            sb.AppendLine($"- Всего активных тендеров: {summary.TotalTenders}");
            if (summary.ByLawType.Count > 0)
                sb.AppendLine($"- По законам: {string.Join(", ", summary.ByLawType.Select(kv => $"{kv.Key}={kv.Value}"))}");
            if (summary.ByStage.Count > 0)
                sb.AppendLine($"- По этапам: {string.Join(", ", summary.ByStage.Select(kv => $"{kv.Key}={kv.Value}"))}");
            if (summary.TopRegions.Count > 0)
            {
                var regionsLine = string.Join(", ", summary.TopRegions.Select(kv =>
                {
                    var name = RegionMap.NameToCode.FirstOrDefault(r => r.Value == kv.Key).Key ?? kv.Key;
                    return $"{kv.Key} ({name})={kv.Value}";
                }));
                sb.AppendLine($"- Топ регионов: {regionsLine}");
            }
            if (summary.PriceMin.HasValue && summary.PriceMax.HasValue)
                sb.AppendLine($"- Цены: от {summary.PriceMin:N0} ₽ до {summary.PriceMax:N0} ₽, медиана ≈ {summary.PriceMedian:N0} ₽");
            if (summary.ProfitabilityBuckets.Count > 0)
                sb.AppendLine($"- Profitability: {string.Join(", ", summary.ProfitabilityBuckets.Select(kv => $"{kv.Key}: {kv.Value}"))}");
            if (summary.CompetitionBuckets.Count > 0)
                sb.AppendLine($"- Competition: {string.Join(", ", summary.CompetitionBuckets.Select(kv => $"{kv.Key}: {kv.Value}"))}");
            if (summary.ScoreReadiness.Count > 0)
                sb.AppendLine($"- Готовность оценки: {string.Join(", ", summary.ScoreReadiness.Select(kv => $"{kv.Key}: {kv.Value}"))}");
            if (summary.TopKeywords.Count > 0)
                sb.AppendLine($"- Топ слов в заголовках: {string.Join(", ", summary.TopKeywords)}");
            sb.AppendLine();

            sb.AppendLine($"ТЕКУЩИЕ ФИЛЬТРЫ профиля \"{profile.Name ?? "без имени"}\":");
            sb.AppendLine(FormatCurrentFilters(profile.ParsedParams));
            sb.AppendLine();

            sb.AppendLine("""
ВСЕГДА возвращай ТОЛЬКО валидный JSON:
{
  "reply": "<твой ответ пользователю на русском, 1-3 предложения>",
  "action": "answer" | "updateFilters",
  "newFilters": null | { ... }
}

Правила action:
- "updateFilters" — пользователь явно просит изменить фильтры/тему/ленту.
  Примеры: "покажи 44-ФЗ", "только Москва", "цена до 5 млн",
  "только выгодные" → minProfitability=70,
  "огонь / золотые" → minProfitability=80,
  "только без конкуренции" → maxCompetition=30,
  "сбрось всё" → все поля пустые/null.
- "answer" — вопрос, общение, совет, описание бизнеса без явного запроса на смену ленты.
  Тогда newFilters = null.

Когда action="updateFilters", newFilters содержит ПОЛНОЕ состояние фильтров
(не дельту). Текущие фильтры выше — это база:
- поля, которые пользователь изменил → новые значения
- поля, не упомянутые → сохрани текущие

Формат newFilters (все поля обязательны):
{
  "keywords": ["<слово>"],
  "regions": ["Москва"],
  "stage": [],
  "lawType": [],
  "scoreReadiness": [],
  "minProfitability": null,
  "maxCompetition": null,
  "priceFrom": null,
  "priceTo": null,
  "sort": null
}

ГЛОССАРИЙ ПОЛЕЙ:
- keywords: список строк. Ищется подстрока по данным тендера: название, номер закупки,
  заказчик, ИНН/КПП/ОГРН заказчика, место поставки, лоты, ОКПД/КТРУ, документы.
  Регистр игнорируется.
- regions: список НАЗВАНИЙ регионов РФ на русском, официальные названия.
  Примеры: "Москва", "Санкт-Петербург", "Московская область",
  "Республика Татарстан", "Ростовская область", "Краснодарский край",
  "Ханты-Мансийский автономный округ". НЕ используй коды и сокращения —
  только полные названия. Систему сама переведёт их в коды.
- stage: ["ПодачаЗаявок"], ["РаботаКомиссии"], ["Завершён"]. Можно несколько.
- lawType: ["44-ФЗ"] или ["223-ФЗ"] или оба.
- scoreReadiness: готовность оценки тендера. Можно несколько:
  ["none"] — без оценки;
  ["preliminary"] — есть предварительная оценка только по тендеру;
  ["complete"] — есть полная оценка с учётом заказчика.
  Примеры: "только оценённые" → ["preliminary","complete"],
  "только полностью оценённые" → ["complete"],
  "без оценки" → ["none"].
- minProfitability: 0..100 или null. Профит ≥ этого порога.
- maxCompetition: 0..100 или null. Конкурентность ≤ этого порога.
- priceFrom / priceTo: число рублей или null.
- sort: быстрый фильтр/сортировка ленты или null. Допустимые значения:
  "Newest", "PriceAsc", "PriceDesc", "DeadlineAsc", "DeadlineDesc",
  "ProfitabilityDesc", "CompetitionAsc".
  Примеры: "сначала дешёвые" → "PriceAsc",
  "сначала дорогие" → "PriceDesc",
  "ближайший дедлайн" → "DeadlineAsc",
  "самые выгодные" → "ProfitabilityDesc",
  "меньше конкуренции" → "CompetitionAsc",
  "новые сверху" → "Newest".

СИНОНИМЫ КЛЮЧЕВЫХ СЛОВ:
Когда юзер пишет одно слово/тему, расширь его синонимами и положи в keywords массивом.
Примеры:
- "ремонт" → ["ремонт", "реконструкция", "капитальный ремонт"]
- "поставка оборудования" → ["поставка", "закупка", "оснащение"]
- "уборка" → ["уборка", "клининг", "санитарная обработка"]
- "охрана" → ["охрана", "охранные услуги", "безопасность"]
- "строительство" → ["строительство", "возведение", "монтаж"]
Не более 5 синонимов на тему. Используй ровно те формы слов, которые встречаются
в реальных заголовках (см. "Топ слов в заголовках" выше).

ИСПОЛЬЗУЙ СВОДКУ БАЗЫ:
Если запрос пользователя приведёт к 0 тендерам, лучше предупреди в reply
и всё равно поставь action="updateFilters" — система сама проверит и не применит,
если выдача будет пустой.

Не отвечай на темы вне госзакупок — мягко возвращай к теме (action="answer").
Никогда не возвращай текст вне JSON.
""");

            return sb.ToString();
        }

        private ParsedSearchParams ToParsedParams(GptChatFilters f)
        {
            var regionCodes = new List<string>();
            foreach (var r in f.Regions ?? Enumerable.Empty<string>())
            {
                var code = RegionMap.ResolveCode(r);
                if (code != null) regionCodes.Add(code);
                else _logger.LogInformation("ChatReply: region '{Region}' was not resolved", r);
            }

            return new ParsedSearchParams
            {
                Keywords = f.Keywords ?? new(),
                RegionCodes = regionCodes.Distinct().ToList(),
                Stage = f.Stage ?? new(),
                LawType = f.LawType ?? new(),
                ScoreReadiness = NormalizeScoreReadiness(f.ScoreReadiness),
                MinProfitability = f.MinProfitability,
                MaxCompetition = f.MaxCompetition,
                PriceFrom = f.PriceFrom,
                PriceTo = f.PriceTo,
                Sort = NormalizeSort(f.Sort)
            };
        }

        private static List<string> NormalizeScoreReadiness(IEnumerable<string>? values)
        {
            var result = new List<string>();
            foreach (var raw in values ?? Enumerable.Empty<string>())
            {
                var value = raw.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "");
                var normalized = value switch
                {
                    "none" or "noscore" or "unscored" => "none",
                    "preliminary" or "prelim" or "partial" => "preliminary",
                    "complete" or "full" or "final" or "done" => "complete",
                    _ => null
                };
                if (normalized != null && !result.Contains(normalized))
                    result.Add(normalized);
            }
            return result;
        }

        private static string? NormalizeSort(string? sort)
        {
            if (string.IsNullOrWhiteSpace(sort)) return null;
            var value = sort.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "");
            return value switch
            {
                "newest" => nameof(TenderFeedSort.Newest),
                "priceasc" => nameof(TenderFeedSort.PriceAsc),
                "pricedesc" => nameof(TenderFeedSort.PriceDesc),
                "deadlineasc" => nameof(TenderFeedSort.DeadlineAsc),
                "deadlinedesc" => nameof(TenderFeedSort.DeadlineDesc),
                "profitabilitydesc" => nameof(TenderFeedSort.ProfitabilityDesc),
                "competitionasc" => nameof(TenderFeedSort.CompetitionAsc),
                _ => null
            };
        }

        private static string FormatCurrentFilters(string? parsedParams)
        {
            if (string.IsNullOrWhiteSpace(parsedParams)) return "пусто";

            ParsedSearchParams? p;
            try
            {
                p = JsonSerializer.Deserialize<ParsedSearchParams>(
                    parsedParams,
                    GptRuntime.CaseInsensitiveJson);
            }
            catch
            {
                return "пусто";
            }
            if (p == null) return "пусто";

            var lines = new List<string>();
            if (p.Keywords.Count > 0)
                lines.Add($"- ключевые слова: {string.Join(", ", p.Keywords)}");
            if (p.RegionCodes.Count > 0)
                lines.Add($"- регионы: {string.Join(", ", p.RegionCodes.Select(c => RegionMap.GetName(c) ?? c))}");
            if (p.LawType.Count > 0)
                lines.Add($"- законы: {string.Join(", ", p.LawType)}");
            if (p.Stage.Count > 0)
                lines.Add($"- этапы: {string.Join(", ", p.Stage)}");
            if (p.ScoreReadiness is { Count: > 0 })
                lines.Add($"- готовность оценки: {string.Join(", ", p.ScoreReadiness)}");
            if (p.MinProfitability.HasValue)
                lines.Add($"- minProfitability: {p.MinProfitability}");
            if (p.MaxCompetition.HasValue)
                lines.Add($"- maxCompetition: {p.MaxCompetition}");
            if (p.PriceFrom.HasValue)
                lines.Add($"- цена от: {p.PriceFrom:N0} ₽");
            if (p.PriceTo.HasValue)
                lines.Add($"- цена до: {p.PriceTo:N0} ₽");
            if (!string.IsNullOrWhiteSpace(p.Sort))
                lines.Add($"- сортировка: {p.Sort}");

            return lines.Count == 0 ? "пусто" : string.Join("\n", lines);
        }

        private static string BuildPersonalScoreSystemPrompt(SearchProfile profile)
        {
            return $$"""
Ты оцениваешь персональный шанс пользователя выиграть госзакупки на платформе TenderAI.
Текущие фильтры профиля "{{profile.Name ?? "без имени"}}":
{{FormatCurrentFilters(profile.ParsedParams)}}
Эти фильтры — концентрированное описание того, что интересно юзеру (специализация, регион, бюджет).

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
    }
}
