using System.Text.Json;

namespace TenderAI.Core.Services
{
    internal static class GptRuntime
    {
        public const string ChatModel = "openai/gpt-4o-mini";
        public static SemaphoreSlim Semaphore { get; } = new(20);

        public static readonly JsonSerializerOptions CaseInsensitiveJson = new()
        {
            PropertyNameCaseInsensitive = true
        };
    }
}
