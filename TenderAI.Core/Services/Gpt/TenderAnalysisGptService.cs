using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    public class TenderAnalysisGptService
    {
        private readonly OpenAiChatCompletionClient _client;
        private readonly IConfiguration _config;
        private readonly ILogger<TenderAnalysisGptService> _logger;

        public TenderAnalysisGptService(
            OpenAiChatCompletionClient client,
            IConfiguration config,
            ILogger<TenderAnalysisGptService> logger)
        {
            _client = client;
            _config = config;
            _logger = logger;
        }

        public async Task<TenderScore?> ScoreTender(Tender tender)
        {
            var userMessage = $"""
            Название: {tender.Title}
            Закон: {tender.LawType}
            Этап: {tender.Stage}
            Цена: {tender.ContractPrice?.StartPrice}
            Заказчик: {tender.Customer?.Organization}
            Регион (код): {tender.RegionCode}
            Способ закупки: {tender.TenderType}
            """;

            var messages = new List<OpenAiChatMessage>
            {
                new("system", """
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
                new("user", userMessage)
            };

            await GptRuntime.Semaphore.WaitAsync();
            try
            {
                var response = await _client.CompleteJsonAsync(
                    GptRuntime.GetModel(_config, "FastScoringModel"),
                    messages);
                var json = response.Content;
                var tenderScore = JsonSerializer.Deserialize<TenderScore>(
                    json,
                    GptRuntime.CaseInsensitiveJson);
                if (tenderScore == null) return null;
                tenderScore.Id = Guid.NewGuid();
                tenderScore.TenderId = tender.Id;
                tenderScore.CreatedAt = DateTime.UtcNow;
                return tenderScore;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "GPT scoring failed for tender {TenderId}", tender.Id);
                return null;
            }
            finally
            {
                GptRuntime.Semaphore.Release();
            }
        }

        public async Task<DeepAnalysisDTO?> DeepAnalyze(
            Tender tender,
            string documentsText,
            CustomerProfileStats? customerStats = null)
        {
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

            var messages = new List<OpenAiChatMessage>
            {
                new("system", BuildDeepAnalysisSystemPrompt()),
                new("user", userMessage)
            };

            await GptRuntime.Semaphore.WaitAsync();
            try
            {
                // Состояние-1 (сухой анализ документов) идёт на ВСЕ тендеры (Free),
                // поэтому модель ДЕШЁВАЯ (FastScoringModel = gpt-4o-mini). Премиум
                // (DeepAnalysisModel = gpt-5.4) тратится только в состоянии-2
                // (CombineWithCustomer): крошечный вход + только PRO. Иначе премиум ×
                // документы × все тендеры мгновенно сжигает баланс.
                var response = await _client.CompleteJsonAsync(
                    GptRuntime.GetModel(_config, "FastScoringModel"),
                    messages,
                    temperature: 0.6f);
                var json = response.Content;

                var parsed = JsonSerializer.Deserialize<DeepAnalysisDTO>(
                    json,
                    GptRuntime.CaseInsensitiveJson);

                if (parsed != null)
                {
                    parsed.TokensIn = response.InputTokenCount;
                    parsed.TokensOut = response.OutputTokenCount;
                    parsed.TokensUsed = response.TotalTokenCount;
                }

                return parsed;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "DeepAnalyze failed for tender {TenderId}", tender.Id);
                return null;
            }
            finally
            {
                GptRuntime.Semaphore.Release();
            }
        }

        // Состояние-2 (дешёвое объединение): берём ГОТОВЫЙ предварительный анализ
        // тендера (состояние-1, по документам, без заказчика) и историю заказчика,
        // и просим GPT свести их в финальную customer-aware оценку. Документы
        // повторно НЕ отправляем — только свой же предыдущий результат + цифры
        // заказчика, поэтому проход дешёвый.
        public async Task<DeepAnalysisDTO?> CombineWithCustomer(
            Tender tender,
            string preliminaryAnalysisJson,
            CustomerProfileStats customerStats)
        {
            var userMessage = $"""
            Тендер: {tender.Title}
            Закон: {tender.LawType}
            Заказчик: {tender.Customer?.Organization}

            ТВОЙ ПРЕДВАРИТЕЛЬНЫЙ АНАЛИЗ (составлен по документам, БЕЗ истории заказчика):
            ---
            {preliminaryAnalysisJson}
            ---

            {DeepAnalysisCustomerHistoryPromptBuilder.Build(customerStats)}
            """;

            var messages = new List<OpenAiChatMessage>
            {
                new("system", BuildCombineSystemPrompt()),
                new("user", userMessage)
            };

            await GptRuntime.Semaphore.WaitAsync();
            try
            {
                var response = await _client.CompleteJsonAsync(
                    GptRuntime.GetModel(_config, "DeepAnalysisModel"),
                    messages,
                    temperature: 0.6f);

                var parsed = JsonSerializer.Deserialize<DeepAnalysisDTO>(
                    response.Content,
                    GptRuntime.CaseInsensitiveJson);

                if (parsed != null)
                {
                    parsed.TokensIn = response.InputTokenCount;
                    parsed.TokensOut = response.OutputTokenCount;
                    parsed.TokensUsed = response.TotalTokenCount;
                }

                return parsed;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "CombineWithCustomer failed for tender {TenderId}", tender.Id);
                return null;
            }
            finally
            {
                GptRuntime.Semaphore.Release();
            }
        }

        private static string BuildCombineSystemPrompt()
        {
            return """
Ты эксперт по госзакупкам (44-ФЗ/223-ФЗ). Ранее ты проанализировал тендер
ТОЛЬКО по документам, без истории заказчика. Сейчас тебе дан твой предыдущий
анализ (в JSON) и блок "ИСТОРИЯ ЗАКАЗЧИКА" с точными агрегатами по прошлым
контрактам заказчика. Обнови анализ, ВПЛЕТАЯ заказчика:

- customerReliability: опирайся на ReliabilityScore/расторжения из истории, не
  угадывай. Если статистика собрана, но контрактов нет — около 50 (неизвестность,
  не риск).
- expectedBidders: учитывай долю контрактов без снижения и круг поставщиков
  заказчика, но не игнорируй специфику текущего ОКПД/ТЗ.
- summary: добавь 1-2 предложения про заказчика (надёжность, как ведёт закупки).
- risks: добавь красные флаги из истории заказчика только если они реально важны
  для подрядчика в этом тендере.
- Остальные компоненты оставь как были, если история их не меняет.

Верни ТОЛЬКО валидный JSON в ТОЙ ЖЕ схеме, что и раньше: summary, confidence,
scores.profitability.components{marginPotential,customerReliability,executionSimplicity},
scores.competition.components{expectedBidders,requirementsStrictness,regionalAvailability},
technicalRequirements, risks, requirementsForBidder. НЕ возвращай overallScore,
recommendation и *.total — их считает бэкенд из компонентов.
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

            return facts + "\n\n" + DeepAnalysisCustomerHistoryPromptBuilder.Build(customerStats);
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
  "description": "<1-2 коротких предложения простым языком: суть закупки и почему такой балл; БЕЗ истории заказчика — это для карточки списка>",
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

УЧЁТ ЛОТОВ ТЕНДЕРА:
Тендер может состоять из одного или нескольких лотов (см. блок
"ЛОТЫ ТЕНДЕРА" в user-message). Каждый лот — отдельная часть закупки
со своей ценой, ОКПД2 и ОКВЭД2.

Если лот один — он соответствует тендеру в целом. Учитывай его ОКПД
при оценке executionSimplicity и regionalAvailability.

Если лотов несколько — обязательно упомяни это в summary одним
предложением, и укажи какой лот наиболее привлекателен с точки зрения
маржи/конкуренции (по названию или номеру). Не нужно делать отдельный
скоринг каждого лота — overallScore агрегирует весь тендер.

ОФИЦИАЛЬНЫЕ МЕТАДАННЫЕ — КАК ИХ ИСПОЛЬЗОВАТЬ:
В user-message есть блок "ОФИЦИАЛЬНЫЕ МЕТАДАННЫЕ ТЕНДЕРА" — это поля,
взятые напрямую с карточки тендера на zakupki. Они точнее, чем то же
самое, извлечённое из текста документов. При противоречии — верь
метаданным. Каждое поле влияет на скоринг строго так:

Обеспечение заявки: крупная сумма или процент >=3% понижает marginPotential
и expectedBidders; очень большое обеспечение относительно НМЦК — commercial risk.

Обеспечение исполнения контракта: процент >=15% — commercial risk и ниже
marginPotential; "не требуется" — плюс к executionSimplicity.

Срок исполнения контракта: если времени мало для объёма работ — risk deadlines
и ниже executionSimplicity.

Национальный режим: запрет/ограничение импортных товаров снижает expectedBidders.
Упомяни, если подрядчику нужен товар российского производства или из ЕАЭС.

Односторонний отказ заказчика: risk legal, severity не ниже medium.

Преимущества для СМП/организаций инвалидов: крупные игроки не участвуют,
expectedBidders ниже; для малого бизнеса это плюс.

Требования к участникам: дополняют requirementsForBidder. Чем жёстче требования,
тем выше requirementsStrictness.

Финансирование по годам: деньги растянуты на 2-3 года — учитывай в
customerReliability и marginPotential.

ИСТОРИЯ ЗАКАЗЧИКА — КАК ЕЁ ИСПОЛЬЗОВАТЬ:
В user-message может быть блок "ИСТОРИЯ ЗАКАЗЧИКА". Это точные агрегаты
по прошлым контрактам/договорам заказчика, а не догадки. Используй их как
baseline при оценке заказчика:

ReliabilityScore заказчика: если указан, считай его главным источником для
customerReliability. Не угадывай надёжность только по названию заказчика.
Если статистика собрана, но контрактов/договоров нет, это unknown/neutral,
а не автоматический риск: customerReliability должен быть около 50, не 0.

Средний % снижения, доля контрактов без снижения, число поставщиков — это
исторический сигнал конкуренции у этого заказчика. Высокая доля контрактов
без снижения обычно означает низкую конкуренцию или устойчивый круг поставщиков.
Учитывай это в expectedBidders, но не игнорируй специфику текущего ОКПД/ТЗ.

Расторжения и redFlags: если есть красные флаги из истории, добавь их в risks
только когда они реально важны для подрядчика в этом тендере.

AiSummary — краткий портрет заказчика, уже подготовленный отдельным анализом.
Используй его для summary и reasoning, но не выдумывай сверх переданных чисел.

КРИТИЧЕСКИ ВАЖНОЕ ПРАВИЛО ПО ЧИСЛАМ:
Каждый числовой балл должен быть разным от тендера к тендеру и точно отражать
конкретные сигналы из документов. Запрещено ставить одинаковые числа для всех
или использовать числа кратные 5/10 без причины.

Пиши summary плотно, без воды. Markdown с короткими разделами: кто заказчик
и что закупает; ключевые характеристики/объём; условия контракта; сигналы и
красные флаги; кому подходит.

КАТЕГОРИИ РИСКОВ:
- legal — кабальные пункты контракта, штрафы, односторонний отказ.
- commercial — отсрочка оплаты >14 дней, удержания, повышенное обеспечение.
- deadlines — сжатые сроки исполнения, неустойки за просрочку.
- documentation — избыточные подтверждения, реестры, формы.
- technical — несовместимость, привязка к бренду, уникальные характеристики.

Требования К УЧАСТНИКУ: лицензии, СРО, опыт, реестры, тех. база, штат.
Требования К ОБЪЕКТУ ЗАКУПКИ: характеристики, объём, ГОСТы, материалы.

КРАЙНИЕ СЛУЧАИ:
- Документы пустые/нерелевантные → confidence=12, в summary напиши что документов недостаточно.
- Документы только на скан/картинках → confidence=18, остальное по метаданным.
""";
        }
    }
}
