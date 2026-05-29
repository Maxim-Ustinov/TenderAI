using System.Text.Json;
using Microsoft.Extensions.Logging;
using OpenAI;
using OpenAI.Chat;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Core.Services
{
    public class CustomerAiSummaryGptService
    {
        private readonly OpenAIClient _client;
        private readonly ILogger<CustomerAiSummaryGptService> _logger;

        public CustomerAiSummaryGptService(
            OpenAIClient client,
            ILogger<CustomerAiSummaryGptService> logger)
        {
            _client = client;
            _logger = logger;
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
                    okveds = GptJson.ParseArray<string>(profile.OkvedsJson)
                },
                stats = new
                {
                    previousSummary = stats.AiSummary,
                    previousReliabilityScore = stats.ReliabilityScore,
                    previousRedFlags = GptJson.ParseArray<string>(stats.RedFlagsJson),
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
                    topSuppliers = GptJson.ParseArray<object>(stats.TopSuppliersJson),
                    topOkpd = GptJson.ParseArray<object>(stats.TopOkpdJson)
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
                - Если previousSummary уже есть, обновляй его минимально: сохраняй основной смысл,
                  меняй только выводы, которые реально стали неверными из-за новых агрегатов.
                - Не перегружай summary точными числами: точные метрики показываются отдельно в UI.
                  В summary используй устойчивые формулировки ("много контрактов", "низкая доля
                  расторжений", "узкий круг поставщиков"), а конкретные числа оставляй для redFlags.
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

            await GptRuntime.Semaphore.WaitAsync();
            try
            {
                var chat = _client.GetChatClient(GptRuntime.ChatModel);
                var response = await chat.CompleteChatAsync(messages, options);
                var json = response.Value.Content[0].Text;

                var parsed = JsonSerializer.Deserialize<CustomerAiSummaryResult>(
                    json,
                    GptRuntime.CaseInsensitiveJson);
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
                _logger.LogError(e,
                    "GenerateCustomerAiSummary failed for INN {Inn}: {Message}",
                    profile.Inn, e.Message);
                return null;
            }
            finally
            {
                GptRuntime.Semaphore.Release();
            }
        }
    }
}
