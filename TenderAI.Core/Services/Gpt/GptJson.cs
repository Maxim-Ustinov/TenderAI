using System.Text.Json;

namespace TenderAI.Core.Services
{
    internal static class GptJson
    {
        public static List<T> ParseArray<T>(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return [];

            try
            {
                return JsonSerializer.Deserialize<List<T>>(
                    json,
                    GptRuntime.CaseInsensitiveJson) ?? [];
            }
            catch
            {
                return [];
            }
        }

        public static T? ParseObject<T>(string? json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                return JsonSerializer.Deserialize<T>(
                    json,
                    GptRuntime.CaseInsensitiveJson);
            }
            catch
            {
                return null;
            }
        }
    }
}
