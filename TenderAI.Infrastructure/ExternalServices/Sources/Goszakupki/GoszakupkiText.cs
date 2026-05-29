using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Единая нормализация текста HTML-узлов для всех парсеров Goszakupki (раньше
    // одинаковый CleanText дублировался в каждом парсере). De-entitize + схлопывание
    // любых пробелов (включая &nbsp;/U+00A0 — .NET \s покрывает Unicode-whitespace)
    // в один ASCII-пробел + trim. Null-safe.
    internal static class GoszakupkiText
    {
        public static string Clean(string? raw) =>
            Regex.Replace(HtmlEntity.DeEntitize(raw ?? string.Empty), @"\s+", " ").Trim();
    }
}
