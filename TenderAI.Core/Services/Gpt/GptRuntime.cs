using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace TenderAI.Core.Services
{
    internal static class GptRuntime
    {
        public const string DefaultModel = "gpt-4o-mini";
        public static SemaphoreSlim Semaphore { get; } = new(20);

        public static readonly JsonSerializerOptions CaseInsensitiveJson = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public static string GetModel(IConfiguration config, string settingName)
        {
            var model = config[$"OpenAI:{settingName}"];
            if (!string.IsNullOrWhiteSpace(model))
                return model;

            model = config["OpenAI:ChatModel"];
            return string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
        }
    }
}
