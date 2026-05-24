using TenderAI.Core.Entities;
using TenderAI.Core.Constants;
using OpenAI;
using OpenAI.Chat;
using System.Text;
using System.Text.Json;
using TenderAI.Core.DTOs;

namespace TenderAI.Core.Services
{
    public class GptService
    {
        private static readonly SemaphoreSlim _semaphore = new(20);
        private readonly OpenAIClient _client;
        private readonly TenderService _tenderService;
        private const string CHAT_MODEL = "openai/gpt-4o-mini";

        public GptService(OpenAIClient client, TenderService tenderService)
        {
            _client = client;
            _tenderService = tenderService;
        }

        public async Task<TenderScore?> ScoreTender(Tender score)
        {
            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };
            var userMessage = $"""
            Название: {score.Title}
            Закон: {score.LawType}
            Этап: {score.Stage}
            Цена: {score.ContractPrice?.StartPrice}
            Заказчик: {score.Customer?.Organization}
            Регион (код): {score.RegionCode}
            Способ закупки: {score.TenderType}
            """;

            var chat = _client.GetChatClient(CHAT_MODEL);
            var messages = new List<ChatMessage>
            {
                new SystemChatMessage ("""
                Ты эксперт по госзакупкам в России (44-ФЗ и 223-ФЗ), оцениваешь тендеры
                для малого и среднего бизнеса.

                Это БЫСТРАЯ оценка по метаданным извещения — без документации.
                Тебе доступно только название, заказчик, цена, регион, тип процедуры.

                Верни ТОЛЬКО валидный JSON:
                {
                  "profitability": <0-100>,
                  "competition": <0-100>,
                  "description": "<5-8 предложений на русском>"
                }

                ПРАВИЛА ДЛЯ DESCRIPTION:
                Никаких общих фраз вроде "среднеинтересный тендер".
                Структурируй: (1) что закупают и для кого — кратко, по сути;
                (2) масштаб контракта и регион — насколько крупный, локальный/межрегиональный;
                (3) сигналы по заказчику — если можно судить по названию организации
                    (бюджетник/коммерция, федеральный/региональный/муниципальный);
                (4) ключевые ОПАСНОСТИ или ПЛЮСЫ на основе названия и метаданных
                    (узкая ниша, типовая поставка, сезонность, срочность по этапу);
                (5) короткий вывод — стоит копать глубже или мимо.
                Пиши плотно, без воды. Конкретные наблюдения важнее красивых формулировок.

                ШКАЛА Profitability (потенциал заработка):
                0-30  — невыгодно (низкая маржа, кабальные условия, сложное исполнение)
                30-50 — рискованно, маржа под давлением
                50-70 — рабочий вариант для специализированного подрядчика
                70-85 — стоит участвовать
                85-100 — отличный тендер (редкая ниша, нормальная цена, понятный заказчик)

                ШКАЛА Competition (ожидаемая конкуренция):
                0-30  — мало конкурентов, специфическая ниша / редкий ОКПД
                30-50 — умеренная конкуренция
                50-70 — обычная для отрасли, демпинг возможен
                70-100 — высокая, демпинг почти гарантирован

                Ставь числа ОБОСНОВАННО, на основе того что видишь в данных.
                Не округляй к 50/70/80 если данные говорят 47 или 73.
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

        public async Task<DeepAnalysisDTO?> DeepAnalyze(
            Tender tender,
            string documentsText,
            CustomerProfileStats? customerStats = null)
        {
            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat(),
                Temperature = 0.6f
            };

            var lotsBlock = BuildLotsBlock(tender);
            var factsBlock = BuildTenderFactsBlock(tender, customerStats);

            var userMessage = $"""
            Тендер для глубокого анализа:

            Название: {tender.Title}
            Закон: {tender.LawType}
            Этап: {tender.Stage}
            Цена: {tender.ContractPrice?.StartPrice} {tender.ContractPrice?.Currency}
            Заказчик: {tender.Customer?.Organization}
            Регион (код): {tender.RegionCode}
            Регион (название): {tender.Customer?.Region}
            Способ закупки: {tender.TenderType}
            Адрес заказчика: {tender.Customer?.PostalAddress}
            Email заказчика: {tender.Customer?.Email}
            Срок подачи заявок: {tender.TenderProcedure?.ApplicationDeadline}
            Дата подведения итогов: {tender.TenderProcedure?.DeterminingSupplierTime}

            {factsBlock}

            {lotsBlock}

            СОДЕРЖИМОЕ ДОКУМЕНТОВ:
            ---
            {documentsText}
            ---
            """;

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage(BuildDeepAnalysisSystemPrompt()),
                new UserChatMessage(userMessage)
            };

            await _semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(CHAT_MODEL);
                var response = await chat.CompleteChatAsync(messages, options);
                var json = response.Value.Content[0].Text;

                var parsed = JsonSerializer.Deserialize<DeepAnalysisDTO>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (parsed != null)
                {
                    parsed.TokensIn = response.Value.Usage?.InputTokenCount;
                    parsed.TokensOut = response.Value.Usage?.OutputTokenCount;
                    parsed.TokensUsed = response.Value.Usage?.TotalTokenCount;
                }

                return parsed;
            }
            catch (Exception e)
            {
                Console.WriteLine($"DeepAnalyze failed: {e.Message}");
                return null;
            }
            finally
            {
                _semaphore.Release();
            }
        }

        public async Task<CustomerAiSummaryResult?> GenerateCustomerAiSummary(
            CustomerProfile profile,
            CustomerProfileStats stats,
            IReadOnlyList<Contract> recentContracts)
        {
            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat(),
                Temperature = 0.4f
            };

            var payload = JsonSerializer.Serialize(new
            {
                customer = new
                {
                    inn = profile.Inn,
                    name = profile.Name,
                    shortName = profile.ShortName,
                    regionOrAddress = profile.Address,
                    okvedsJson = profile.OkvedsJson
                },
                stats = new
                {
                    stats.TotalContracts,
                    stats.TotalContractsValue,
                    stats.ContractsLast12Months,
                    stats.AvgSavingsPercent,
                    stats.UniqueSuppliersCount,
                    stats.ContractsWithoutSavingsPercent,
                    stats.SmpContractsCount,
                    stats.SmpContractsPercent,
                    stats.TerminatedContractsCount,
                    stats.TerminatedContractsPercent,
                    stats.AvgContractValue,
                    stats.TopSuppliersJson,
                    stats.TopOkpdJson
                },
                recentContracts = recentContracts.Select(c => new
                {
                    c.RegistryNumber,
                    c.LawType,
                    c.SupplierName,
                    c.SupplierInn,
                    c.FinalPrice,
                    c.SavingsPercent,
                    c.OkpdCode,
                    c.OkpdName,
                    c.Stage,
                    c.ConcludedAt,
                    c.IsTerminated,
                    c.IsSmp
                })
            });

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("""
                Ты аналитик госзакупок РФ для малого и среднего бизнеса.

                На основе статистики заказчика напиши короткий портрет его поведения в закупках.
                Аудитория — поставщик, который решает, стоит ли участвовать в тендерах этого заказчика.

                Верни ТОЛЬКО валидный JSON:
                {
                  "summary": "<3-5 предложений на русском>",
                  "reliabilityScore": <0-100>,
                  "redFlags": ["<конкретный красный флаг>", "..."]
                }

                Правила:
                - Без воды и маркетинговых фраз. Только выводы из переданных чисел.
                - Не придумывай факты, которых нет в статистике.
                - Если данных мало или они неполные, прямо скажи об этом в summary.
                - reliabilityScore оценивает предсказуемость/надёжность заказчика для поставщика:
                  80-100 — много контрактов, низкие расторжения, здоровая конкуренция;
                  55-79 — обычный заказчик без ярких проблем;
                  30-54 — есть заметные риски или мало данных;
                  0-29 — высокая доля проблем/расторжений или статистика крайне слабая.
                - redFlags должны ссылаться на конкретные цифры: расторжения, нулевая экономия,
                  слишком узкий круг поставщиков, мало данных.
                - Если серьёзных красных флагов нет, верни пустой массив.
                """),
                new UserChatMessage("Статистика заказчика JSON:\n" + payload)
            };

            await _semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(CHAT_MODEL);
                var response = await chat.CompleteChatAsync(messages, options);
                var json = response.Value.Content[0].Text;

                var parsed = JsonSerializer.Deserialize<CustomerAiSummaryResult>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (parsed == null) return null;

                parsed.ReliabilityScore = Math.Clamp(parsed.ReliabilityScore, 0, 100);
                parsed.RedFlags ??= [];
                parsed.TokensIn = response.Value.Usage?.InputTokenCount;
                parsed.TokensOut = response.Value.Usage?.OutputTokenCount;
                parsed.TokensUsed = response.Value.Usage?.TotalTokenCount;
                return parsed;
            }
            catch (Exception e)
            {
                Console.WriteLine($"GenerateCustomerAiSummary failed: {e.Message}");
                return null;
            }
            finally
            {
                _semaphore.Release();
            }
        }

        public async Task<ChatActionResult?> ChatReply(SearchProfile profile, List<ChatMessageDTO> history, string userMessage)
        {
            var summary = _tenderService.GetDatabaseSummary();

            var messages = new List<ChatMessage>();
            messages.Add(new SystemChatMessage(BuildChatSystemPrompt(profile, summary)));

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
                    NewFilters = profileUpdated ? ToParsedParams(parsed.NewFilters!) : null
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
            messages.Add(new SystemChatMessage(BuildPersonalScoreSystemPrompt(profile)));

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
  "minProfitability": null,
  "maxCompetition": null,
  "priceFrom": null,
  "priceTo": null
}

ГЛОССАРИЙ ПОЛЕЙ:
- keywords: список строк. Ищется подстрока в названии тендера. Регистр игнорируется.
- regions: список НАЗВАНИЙ регионов РФ на русском, официальные названия.
  Примеры: "Москва", "Санкт-Петербург", "Московская область",
  "Республика Татарстан", "Ростовская область", "Краснодарский край",
  "Ханты-Мансийский автономный округ". НЕ используй коды и сокращения —
  только полные названия. Систему сама переведёт их в коды.
- stage: ["ПодачаЗаявок"], ["РаботаКомиссии"], ["Завершён"]. Можно несколько.
- lawType: ["44-ФЗ"] или ["223-ФЗ"] или оба.
- minProfitability: 0..100 или null. Профит ≥ этого порога.
- maxCompetition: 0..100 или null. Конкурентность ≤ этого порога.
- priceFrom / priceTo: число рублей или null.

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
Если запрос пользователя приведёт к 0 тендерам (например юзер просит регион,
которого нет в "Топ регионов", или Profitability>80 при пустом бакете "80+"),
лучше предупреди в reply ("в базе сейчас почти нет таких тендеров")
и всё равно поставь action="updateFilters" — система сама проверит и не применит,
если выдача будет пустой.

Не отвечай на темы вне госзакупок — мягко возвращай к теме (action="answer").
Никогда не возвращай текст вне JSON.
""");

            return sb.ToString();
        }

        // GPT возвращает регионы названиями — переводим в коды ОКАТО
        // детерминированно через RegionMap. Нераспознанные названия отбрасываем
        // (логируем), чтобы кривой регион не попал в фильтр.
        private static ParsedSearchParams ToParsedParams(GptChatFilters f)
        {
            var regionCodes = new List<string>();
            foreach (var r in f.Regions ?? Enumerable.Empty<string>())
            {
                var code = RegionMap.ResolveCode(r);
                if (code != null) regionCodes.Add(code);
                else Console.WriteLine($"ChatReply: регион '{r}' не распознан — пропущен");
            }

            return new ParsedSearchParams
            {
                Keywords = f.Keywords ?? new(),
                RegionCodes = regionCodes.Distinct().ToList(),
                Stage = f.Stage ?? new(),
                LawType = f.LawType ?? new(),
                MinProfitability = f.MinProfitability,
                MaxCompetition = f.MaxCompetition,
                PriceFrom = f.PriceFrom,
                PriceTo = f.PriceTo
            };
        }

        // Текущие фильтры профиля для промпта. Регионы — НАЗВАНИЯМИ (не коды),
        // чтобы GPT не пытался расшифровывать коды ОКАТО (делает это плохо).
        private static string FormatCurrentFilters(string? parsedParams)
        {
            if (string.IsNullOrWhiteSpace(parsedParams)) return "пусто";

            ParsedSearchParams? p;
            try
            {
                p = JsonSerializer.Deserialize<ParsedSearchParams>(
                    parsedParams,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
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
            if (p.MinProfitability.HasValue)
                lines.Add($"- minProfitability: {p.MinProfitability}");
            if (p.MaxCompetition.HasValue)
                lines.Add($"- maxCompetition: {p.MaxCompetition}");
            if (p.PriceFrom.HasValue)
                lines.Add($"- цена от: {p.PriceFrom:N0} ₽");
            if (p.PriceTo.HasValue)
                lines.Add($"- цена до: {p.PriceTo:N0} ₽");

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

        private static string BuildLotsBlock(Tender tender)
        {
            if (tender.Lots == null || tender.Lots.Count == 0)
                return "ЛОТЫ ТЕНДЕРА: данные не загружены";

            var sb = new StringBuilder();
            sb.AppendLine($"ЛОТЫ ТЕНДЕРА (всего: {tender.Lots.Count}):");
            foreach (var lot in tender.Lots.OrderBy(l => l.LotNumber))
            {
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(lot.Title)) parts.Add(lot.Title);
                if (lot.StartPrice.HasValue) parts.Add($"НМЦК: {lot.StartPrice.Value:N0} ₽");
                if (!string.IsNullOrEmpty(lot.OkpdCode))
                    parts.Add($"ОКПД2: {lot.OkpdCode}{(string.IsNullOrEmpty(lot.OkpdDescription) ? "" : " " + lot.OkpdDescription)}");
                if (!string.IsNullOrEmpty(lot.OkvedCode))
                    parts.Add($"ОКВЭД2: {lot.OkvedCode}{(string.IsNullOrEmpty(lot.OkvedDescription) ? "" : " " + lot.OkvedDescription)}");
                if (lot.Quantity.HasValue)
                    parts.Add($"Количество: {lot.Quantity.Value:0.##}{(string.IsNullOrEmpty(lot.Unit) ? "" : " " + lot.Unit)}");
                if (lot.PricePerUnit.HasValue)
                    parts.Add($"Цена за ед.: {lot.PricePerUnit.Value:N0} ₽");
                if (lot.HasNationalRegime == true)
                    parts.Add("применён нацрежим (ограничение импорта)");
                if (!string.IsNullOrEmpty(lot.DetailedDescription))
                    parts.Add($"Характеристики: {lot.DetailedDescription}");

                sb.AppendLine($"{lot.LotNumber}. {string.Join("; ", parts)}");
            }
            return sb.ToString().TrimEnd();
        }

        // Собирает официальные метаданные тендера (поля Фаз 1-5) в текстовый блок
        // для user-message DeepAnalyze. Пустые поля пропускаются — экономия токенов.
        private static string BuildTenderFactsBlock(Tender tender, CustomerProfileStats? customerStats = null)
        {
            var lines = new List<string>();

            var ba = tender.BidAssurance;
            if (ba != null && (ba.Required != null || ba.Amount != null || ba.Percent != null))
            {
                var v = ba.Required == false ? "не требуется"
                    : ba.Amount.HasValue ? $"{ba.Amount.Value:N0} ₽"
                    : ba.Percent.HasValue ? $"{ba.Percent.Value:0.##}% от НМЦК"
                    : "требуется (размер не указан)";
                lines.Add($"Обеспечение заявки: {v}");
            }

            var ea = tender.ExecutionAssurance;
            if (ea != null && (ea.Required != null || ea.Percent != null))
            {
                var v = ea.Required == false ? "не требуется"
                    : ea.Percent.HasValue ? $"{ea.Percent.Value:0.##}% от цены контракта"
                    : "требуется (размер не указан)";
                lines.Add($"Обеспечение исполнения контракта: {v}");
            }

            var ce = tender.ContractExecution;
            if (ce != null)
            {
                if (ce.EndDate.HasValue || ce.StartDate.HasValue || !string.IsNullOrEmpty(ce.StartDescription))
                {
                    var start = ce.StartDate?.ToString("dd.MM.yyyy")
                        ?? ce.StartDescription ?? "не указано";
                    var end = ce.EndDate?.ToString("dd.MM.yyyy") ?? "не указано";
                    lines.Add($"Срок исполнения контракта: с «{start}» по «{end}»");
                }
                if (ce.IsOwnFunds == true)
                    lines.Add("Закупка за счёт собственных средств заказчика (не бюджетные деньги)");
            }

            if (!string.IsNullOrEmpty(tender.NationalRegime))
                lines.Add("Применяется национальный режим по ст. 14 (запрет/ограничение импортных товаров)");

            var cc = tender.ContractConditions;
            if (cc != null)
            {
                if (!string.IsNullOrEmpty(cc.DeliveryPlace))
                    lines.Add($"Место поставки: {cc.DeliveryPlace}");
                if (cc.UnilateralRefusal == true)
                    lines.Add("Предусмотрен односторонний отказ заказчика от контракта (ст. 95)");
            }

            var pr = tender.ParticipantRequirements;
            if (pr != null)
            {
                if (pr.Privileges is { Length: > 0 })
                    lines.Add($"Преимущества: {string.Join("; ", pr.Privileges)}");
                if (pr.Requirements is { Length: > 0 })
                    lines.Add($"Требования к участникам (из извещения): {string.Join("; ", pr.Requirements)}");
            }

            var qw = tender.QualityWarranty;
            if (qw != null && (!string.IsNullOrEmpty(qw.Period) || qw.Required == true))
            {
                var v = !string.IsNullOrEmpty(qw.Period) ? qw.Period : "требуется";
                lines.Add($"Гарантия качества: {v}");
            }

            if (tender.FinancialAssurance is { Count: > 0 })
            {
                var byYear = tender.FinancialAssurance
                    .Where(f => f.Category == "total")
                    .OrderBy(f => f.Year ?? 9999)
                    .Select(f => $"{(f.Year?.ToString() ?? "далее")}: {f.Amount:N0} ₽")
                    .ToList();
                if (byYear.Count > 0)
                    lines.Add($"Финансирование по годам: {string.Join("; ", byYear)}");
            }

            var facts = lines.Count == 0
                ? "ОФИЦИАЛЬНЫЕ МЕТАДАННЫЕ ТЕНДЕРА: детальные поля ещё не загружены"
                : "ОФИЦИАЛЬНЫЕ МЕТАДАННЫЕ ТЕНДЕРА (с карточки zakupki — точные данные, "
                    + "при противоречии с документами верь этим полям):\n"
                    + string.Join("\n", lines.Select(l => "- " + l));

            return facts + "\n\n" + BuildCustomerHistoryBlock(customerStats);
        }

        private static string BuildCustomerHistoryBlock(CustomerProfileStats? stats)
        {
            if (stats == null)
                return "ИСТОРИЯ ЗАКАЗЧИКА: данных по прошлым контрактам пока нет.";

            if (stats.TotalContracts == 0)
                return "ИСТОРИЯ ЗАКАЗЧИКА: в базе нет контрактов для статистики.";

            var lines = new List<string>
            {
                $"Всего контрактов/договоров в истории: {stats.TotalContracts}",
                $"За последние 12 месяцев: {stats.ContractsLast12Months}",
                $"Общая сумма контрактов: {stats.TotalContractsValue:N0} ₽",
                $"Уникальных поставщиков: {stats.UniqueSuppliersCount}",
                $"Контрактов без снижения цены: {stats.ContractsWithoutSavingsPercent:0.##}%",
                $"Доля СМП-контрактов: {stats.SmpContractsPercent:0.##}%",
                $"Расторгнутых/прекращённых контрактов: {stats.TerminatedContractsPercent:0.##}%",
                $"Средний размер контракта: {(stats.AvgContractValue.HasValue ? stats.AvgContractValue.Value.ToString("N0") + " ₽" : "нет данных")}"
            };

            if (stats.AvgSavingsPercent.HasValue)
                lines.Add($"Средний процент снижения цены: {stats.AvgSavingsPercent.Value:0.##}%");
            else
                lines.Add("Средний процент снижения цены: нет данных");

            if (stats.AvgParticipantsPerContract.HasValue)
                lines.Add($"Среднее число участников на контракт: {stats.AvgParticipantsPerContract.Value:0.##}");

            if (stats.ReliabilityScore.HasValue)
                lines.Add($"ReliabilityScore заказчика: {stats.ReliabilityScore.Value}/100 (готовый компонент customerReliability)");

            if (!string.IsNullOrWhiteSpace(stats.TopSuppliersJson))
                lines.Add($"Топ поставщиков JSON: {stats.TopSuppliersJson}");

            if (!string.IsNullOrWhiteSpace(stats.TopOkpdJson))
                lines.Add($"Топ ОКПД2 JSON: {stats.TopOkpdJson}");

            if (!string.IsNullOrWhiteSpace(stats.RedFlagsJson))
                lines.Add($"Красные флаги из истории JSON: {stats.RedFlagsJson}");

            if (!string.IsNullOrWhiteSpace(stats.AiSummary))
            {
                lines.Add("");
                lines.Add("Краткий портрет заказчика:");
                lines.Add(stats.AiSummary.Trim());
            }

            return "ИСТОРИЯ ЗАКАЗЧИКА (точные агрегаты по контрактам, используй как baseline):\n"
                + string.Join("\n", lines.Select(l => string.IsNullOrEmpty(l) ? "" : "- " + l));
        }

        private static string BuildDeepAnalysisSystemPrompt()
        {
            return """
Ты эксперт по госзакупкам в России (44-ФЗ и 223-ФЗ) с 10-летним опытом
участия в торгах. Делаешь глубокий анализ тендера на основе документации
(ТЗ, проект контракта, обоснование НМЦК, спецификации, протоколы).

Аудитория — малый и средний бизнес. Никаких общих фраз ("интересный тендер")
или абстрактных оценок ("высокий риск"). Только конкретные наблюдения из
текста документов с привязкой к фактам.

ВСЕГДА возвращай ТОЛЬКО валидный JSON в этой схеме:

{
  "summary": "<markdown 5-12 предложений с разделами>",
  "confidence": <0-100>,
  "scores": {
    "profitability": {
      "components": {
        "marginPotential":    { "score": <0-100>, "reasoning": "<1-2 предложения>" },
        "customerReliability":{ "score": <0-100>, "reasoning": "<1-2 предложения>" },
        "executionSimplicity":{ "score": <0-100>, "reasoning": "<1-2 предложения>" }
      }
    },
    "competition": {
      "components": {
        "expectedBidders":        { "score": <0-100>, "reasoning": "<1-2 предложения>" },
        "requirementsStrictness": { "score": <0-100>, "reasoning": "<1-2 предложения>" },
        "regionalAvailability":   { "score": <0-100>, "reasoning": "<1-2 предложения>" }
      }
    }
  },
  "technicalRequirements": ["<требование 1>", "<требование 2>", ...],
  "risks": [
    { "category": "legal|commercial|deadlines|documentation|technical",
      "severity": "high|medium|low",
      "text": "<конкретное наблюдение из документации>" }
  ],
  "requirementsForBidder": [
    { "requirement": "<например 'Лицензия СРО на проектирование'>", "isCritical": true }
  ]
}

ВАЖНО: НЕ возвращай поля overallScore, recommendation, profitability.total, competition.total.
Эти агрегаты считает бэкенд из твоих компонентов по детерминированной формуле.
Твоя задача — выставить КОМПОНЕНТЫ так, чтобы они точно отражали факты из документов.

═══════════════════════════════════════════════════════
УЧЁТ ЛОТОВ ТЕНДЕРА:
═══════════════════════════════════════════════════════
Тендер может состоять из одного или нескольких лотов (см. блок
"ЛОТЫ ТЕНДЕРА" в user-message). Каждый лот — отдельная часть закупки
со своей ценой, ОКПД2 и ОКВЭД2.

• Если лот ОДИН — он соответствует тендеру в целом. Учитывай его ОКПД
  при оценке executionSimplicity и regionalAvailability.

• Если лотов НЕСКОЛЬКО — обязательно упомяни это в summary одним
  предложением, и укажи какой лот наиболее привлекателен с точки зрения
  маржи/конкуренции (по названию или номеру). Не нужно делать отдельный
  скоринг каждого лота — overallScore агрегирует весь тендер.

ОКПД2 — это сигнал что именно закупают. Узкоспециализированные
коды (например медицинские реагенты, точные приборы) обычно дают
низкий expectedBidders и высокий marginPotential. Массовые коды
(канцелярия, продукты, общестрой) — наоборот.

═══════════════════════════════════════════════════════
ОФИЦИАЛЬНЫЕ МЕТАДАННЫЕ — КАК ИХ ИСПОЛЬЗОВАТЬ:
═══════════════════════════════════════════════════════
В user-message есть блок "ОФИЦИАЛЬНЫЕ МЕТАДАННЫЕ ТЕНДЕРА" — это поля,
взятые напрямую с карточки тендера на zakupki. Они ТОЧНЕЕ, чем то же
самое, извлечённое из текста документов. При противоречии — верь
метаданным. Каждое поле влияет на скоринг СТРОГО так:

▶ Обеспечение заявки — деньги, которые участник замораживает на время
  торгов (вернутся проигравшим после торгов):
  - сумма крупная или процент ≥3% → понижай marginPotential (оборотные
    средства заморожены — для малого бизнеса это реальная нагрузка)
    И понижай expectedBidders (мелкие игроки отсеиваются — конкуренция ниже).
  - если обеспечение очень велико относительно НМЦК → добавь risk commercial.
  - "не требуется" → нейтрально, риск не добавляй.

▶ Обеспечение исполнения контракта:
  - процент ≥15% → risk commercial + понижай marginPotential.
  - 5-15% → норма, влияние лёгкое.
  - "не требуется" → плюс к executionSimplicity.

▶ Срок исполнения контракта:
  - сопоставь срок с объёмом работ из документов. Если времени мало для
    такого объёма → risk deadlines (severity по жёсткости) + понижай
    executionSimplicity.

▶ Закупка за счёт собственных средств заказчика:
  - деньги НЕ бюджетные (обычно коммерческие/автономные заказчики).
    Слегка понижай customerReliability — нет гарантии бюджетного
    финансирования.

▶ Национальный режим (ст. 14):
  - запрет/ограничение импортных товаров. Понижает expectedBidders
    (импортёры и перепродавцы импорта отсеиваются) → конкуренция НИЖЕ.
    Обязательно упомяни в summary: подрядчику нужен товар российского
    производства или из ЕАЭС.

▶ Односторонний отказ заказчика от контракта:
  - "предусмотрен" → risk legal (заказчик может разорвать контракт
    в одностороннем порядке), severity не ниже medium.

▶ Преимущества (для СМП, организаций инвалидов):
  - закупка только для СМП → крупные игроки не участвуют, expectedBidders
    ниже. Для самого малого бизнеса это плюс — отметь в summary.

▶ Требования к участникам (из извещения):
  - дополняют requirementsForBidder. Чем жёстче (лицензии, СРО, реестры,
    опыт) — тем выше requirementsStrictness.

▶ Гарантия качества:
  - длительный срок (>12 мес) → доп. обязательства подрядчика, лёгкое
    понижение executionSimplicity.

▶ Финансирование по годам:
  - деньги растянуты на 2-3 года → длинный контракт, оплата придёт не
    сразу. Учитывай в customerReliability и marginPotential (ресурсы
    заморожены надолго).

НЕ дублируй метаданные в risks, если поле нейтрально. Риск добавляй
только когда поле реально создаёт проблему для подрядчика.

═══════════════════════════════════════════════════════
ИСТОРИЯ ЗАКАЗЧИКА — КАК ЕЁ ИСПОЛЬЗОВАТЬ:
═══════════════════════════════════════════════════════
В user-message может быть блок "ИСТОРИЯ ЗАКАЗЧИКА". Это точные агрегаты
по прошлым контрактам/договорам заказчика, а не догадки. Используй их как
baseline при оценке заказчика:

▶ ReliabilityScore заказчика:
  - если указан, считай его главным источником для компонента
    customerReliability. Не угадывай надёжность только по названию заказчика.

▶ Средний % снижения, доля контрактов без снижения, число поставщиков:
  - это исторический сигнал конкуренции у этого заказчика.
  - высокая доля контрактов без снижения обычно означает низкую конкуренцию
    или устойчивый круг поставщиков. Учитывай это в expectedBidders, но
    не игнорируй специфику текущего ОКПД/ТЗ.

▶ Расторжения и redFlags:
  - если есть красные флаги из истории, добавь их в risks только когда они
    реально важны для подрядчика в этом тендере. Не дублируй нейтральные
    статистические факты как риски.

▶ AiSummary:
  - это краткий портрет заказчика, уже подготовленный отдельным анализом.
    Используй его для summary и reasoning, но не выдумывай сверх переданных
    чисел.

═══════════════════════════════════════════════════════
КРИТИЧЕСКИ ВАЖНОЕ ПРАВИЛО ПО ЧИСЛАМ:
═══════════════════════════════════════════════════════
Каждый числовой балл должен быть РАЗНЫМ от тендера к тендеру и точно
отражать конкретные сигналы из документов. КАТЕГОРИЧЕСКИ ЗАПРЕЩЕНО:
- Ставить одинаковые числа (70/80/85) для всех или большинства тендеров.
- Использовать числа кратные 5 или 10 без обоснованной причины
  (вместо 70 → 67 или 72; вместо 80 → 83 или 77).
- Ставить число "по умолчанию", если не уверен — лучше понизь Confidence.

Каждый компонент должен иметь конкретную ПРИВЯЗКУ К ФАКТУ из документации,
которая обосновывает почему именно это число, а не +/- 15 от него.

═══════════════════════════════════════════════════════
ПРАВИЛА ДЛЯ SUMMARY:
═══════════════════════════════════════════════════════
Пиши плотно, без воды. Markdown с короткими разделами:
- Кто заказчик и что закупает (1-2 предложения, по сути).
- Ключевые тех. характеристики/объём.
- Условия контракта (срок, оплата, штрафы, обеспечение).
- Сигналы — что бросилось в глаза (плюсы и/или красные флаги).
- Кому подходит — короткий вывод о профиле подрядчика.

═══════════════════════════════════════════════════════
ПРИЗНАКИ ДЛЯ КАЖДОГО КОМПОНЕНТА (не диапазоны, а конкретика):
═══════════════════════════════════════════════════════

▶ PROFITABILITY (потенциал заработка):

  • marginPotential — какая маржа реалистична.
    LOW (10-35): обоснование НМЦК скудное, цены ниже рынка/демпинг, типовой
      товар с минимальной маржой (медицинские расходники, типовые услуги).
    MID (40-65): цены примерно на уровне рынка, маржа есть но не выдающаяся.
    HIGH (70-95): цены выше рынка на 10%+, специализированный/уникальный
      продукт, сложная работа с высокой добавленной стоимостью.

  • customerReliability — как платит заказчик.
    LOW (10-35): муниципальный/местный бюджет с историей задержек, ОЭС
      с длительной отсрочкой (>30 дней), удержания/неустойки в проекте.
    MID (40-65): региональный бюджет или коммерческая организация без
      ярких маркеров, оплата 14-30 дней.
    HIGH (70-95): федеральный заказчик, оплата 7-14 дней без удержаний,
      крупный коммерческий заказчик с историей.

  • executionSimplicity — простота исполнения.
    LOW (10-35): сложное ТЗ, нестандартные характеристики, привязка к
      конкретному бренду/ГОСТу, требуется проектирование/монтаж/гарантия.
    MID (40-65): типовая поставка с умеренными требованиями.
    HIGH (70-95): простая поставка готового товара со склада, минимальные
      условия, короткий цикл сделки.

▶ COMPETITION (ожидаемая конкуренция за ЭТОТ конкретный тендер):

  ВАЖНО: оценивай конкуренцию ПО ЭТОЙ ЗАКУПКЕ/ОКПД2, а не общую плотность
  поставщиков в регионе. Уникальный товар = мало конкурентов = низкая
  конкуренция = НИЗКИЙ балл здесь.

  • expectedBidders — сколько участников реально подадут заявку.
    LOW (10-35): узкая ниша, специализированный продукт без аналогов,
      малая стоимость контракта (<200к ₽) делает его невыгодным для крупных
      игроков, удалённый/труднодоступный регион.
    MID (40-65): средняя ниша, контракт 200к-5М ₽, типовой продукт с
      несколькими реальными производителями.
    HIGH (70-95): массовый рынок (типовая поставка), крупный контракт >5М ₽,
      центральные регионы РФ, низкие требования к участнику.

  • requirementsStrictness — жёсткость требований К УЧАСТНИКУ (НЕ к товару).
    LOW (10-35): требования отсутствуют или формальные.
    MID (40-65): нужны типовые сертификаты или лицензии, опыт от 1 года.
    HIGH (70-95): СРО, опыт исполнения 3+ контрактов в нише, реестры,
      специфические допуски, лицензии Росздравнадзора и подобное.
    ПРИМЕЧАНИЕ: высокий балл ЗДЕСЬ снижает конкуренцию (меньше игроков
    могут участвовать), это будет учтено в total competition.

  • regionalAvailability — географическая концентрация поставщиков
    ИМЕННО этого продукта/услуги.
    LOW (10-35): продукт сложно достать в регионе заказчика, требуется
      завоз издалека/импорт, риски доставки.
    MID (40-65): продукт доступен в крупных городах региона.
    HIGH (70-95): продукт массово доступен в любом регионе, оптовые
      склады распространены.

═══════════════════════════════════════════════════════
CONFIDENCE — уверенность в выводах:
═══════════════════════════════════════════════════════
- 80-95: документация полная, ТЗ детальное, контракт подробный.
- 55-75: часть информации отсутствует, но картина ясна.
- 25-50: мало данных, оценка ориентировочная.
- 5-20:  почти нет полезной информации в документах.
Не округляй к 85 — если документы средние, ставь 67 или 72.

═══════════════════════════════════════════════════════
КАТЕГОРИИ РИСКОВ (строго из списка):
═══════════════════════════════════════════════════════
- legal — кабальные пункты контракта, штрафы, односторонний отказ,
  невыгодная подсудность.
- commercial — отсрочка оплаты >14 дней, удержания, повышенное обеспечение,
  непрозрачные неустойки.
- deadlines — сжатые сроки исполнения, неустойки за просрочку.
- documentation — избыточные подтверждения, реестры, формы.
- technical — несовместимость, привязка к бренду, уникальные характеристики.

severity:
- high   — может привести к убыткам или дисквалификации
- medium — потребует усилий, но управляемо
- low    — упомянуть стоит, но не критично

═══════════════════════════════════════════════════════
REQUIREMENTS FOR BIDDER:
═══════════════════════════════════════════════════════
Требования К УЧАСТНИКУ (а не к товару): лицензии, СРО, опыт, реестры,
тех. база, штат. isCritical=true если без этого дисквалификация.

═══════════════════════════════════════════════════════
TECHNICAL REQUIREMENTS:
═══════════════════════════════════════════════════════
Требования К ОБЪЕКТУ ЗАКУПКИ: характеристики, объём, ГОСТы, материалы.

═══════════════════════════════════════════════════════
КРАЙНИЕ СЛУЧАИ:
═══════════════════════════════════════════════════════
- Документы пустые/нерелевантные → confidence=12, recommendation="review",
  в Summary напиши что документов недостаточно.
- Документы только на скан/картинках → confidence=18, остальное по метаданным.
""";
        }
    }
}
