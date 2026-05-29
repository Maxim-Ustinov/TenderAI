using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    // Парсер карточки организации заказчика на zakupki.gov.ru.
    //
    // Это первый парсер, который пишется уже под Parser Observability:
    // наружу отдаёт ParseResult<CustomerProfile>, заполняет fields coverage
    // и issues, чтобы при изменении вёрстки сразу было видно, какое поле
    // отвалилось и на какой странице.
    public class CustomerOrganizationParser
    {
        public const string ParserName = "Goszakupki.CustomerOrganizationParser";

        public List<string> ExtractOrganizationInfoUrls(string searchHtml)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(searchHtml);

            var links = doc.DocumentNode
                .SelectNodes("//a[@href]")
                ?.Select(a => a.GetAttributeValue("href", ""))
                .Where(h => h.Contains("/epz/organization/view", StringComparison.OrdinalIgnoreCase)
                            && (h.Contains("agencyId=", StringComparison.OrdinalIgnoreCase)
                                || h.Contains("organizationCode=", StringComparison.OrdinalIgnoreCase)))
                .Select(ToAbsoluteUrl)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return links ?? [];
        }

        public ParseResult<CustomerProfile> ParseInfoPage(string html, string sourceUrl, string? expectedInn)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var normalizedExpectedInn = NormalizeTaxId(expectedInn, 10, 12);

            var profile = new CustomerProfile
            {
                Id = Guid.NewGuid(),
                Inn = normalizedExpectedInn ?? "",
                CreatedAt = DateTime.UtcNow,
                ProfileSyncedAt = DateTime.UtcNow,
                SyncStatus = "ok"
            };

            profile.Inn = NormalizeTaxId(FindValue(doc, "ИНН"), 10, 12) ?? normalizedExpectedInn ?? "";
            profile.Kpp = NormalizeTaxId(FindValue(doc, "КПП"), 9);
            profile.Ogrn = NormalizeTaxId(FindValue(doc, "ОГРН"), 13, 15);
            profile.Name = FindValue(doc,
                "Полное наименование",
                "Полное наименование организации",
                "Наименование организации",
                "Наименование");
            profile.ShortName = FindValue(doc,
                "Сокращенное наименование",
                "Сокращённое наименование",
                "Краткое наименование");
            profile.Address = FindValue(doc,
                "Адрес",
                "Место нахождения",
                "Почтовый адрес",
                "Адрес места нахождения");
            profile.RegisteredAt = ParseDate(FindValue(doc,
                "Дата постановки на учет в ЕИС",
                "Дата постановки на учёт в ЕИС",
                "Дата регистрации в ЕИС",
                "Дата регистрации"));
            profile.OkpoCode = NormalizeDigits(FindValue(doc, "ОКПО"));
            profile.OkatoCode = NormalizeDigits(FindValue(doc, "ОКАТО"));
            profile.OktmoCode = NormalizeDigits(FindValue(doc, "ОКТМО"));
            profile.ContactEmail = FindEmail(doc);
            profile.ContactPhone = FindValue(doc,
                "Номер контактного телефона",
                "Контактный телефон",
                "Телефон");
            profile.OkvedsJson = ToJson(FindOkveds(doc));
            profile.IcoCodesJson = ToJson(FindIcoCodes(doc));

            var result = new ParseResult<CustomerProfile>
            {
                Success = true,
                Item = profile,
                ParserName = ParserName,
                SourceUrl = sourceUrl
            };

            Mark(result, "Inn", !string.IsNullOrWhiteSpace(profile.Inn));
            Mark(result, "Name", !string.IsNullOrWhiteSpace(profile.Name));
            Mark(result, "Kpp", !string.IsNullOrWhiteSpace(profile.Kpp));
            Mark(result, "Ogrn", !string.IsNullOrWhiteSpace(profile.Ogrn));
            Mark(result, "Address", !string.IsNullOrWhiteSpace(profile.Address));
            Mark(result, "RegisteredAt", profile.RegisteredAt != null);
            Mark(result, "Okveds", !string.IsNullOrWhiteSpace(profile.OkvedsJson));
            Mark(result, "IcoCodes", !string.IsNullOrWhiteSpace(profile.IcoCodesJson));

            if (!string.IsNullOrWhiteSpace(normalizedExpectedInn)
                && !string.Equals(profile.Inn, normalizedExpectedInn, StringComparison.OrdinalIgnoreCase))
            {
                result.Success = false;
                result.FailureCategory = ParseFailureCategory.Semantic;
                result.AddIssue(
                    $"Parsed INN '{profile.Inn}' differs from expected '{normalizedExpectedInn}'",
                    "Inn",
                    ParseIssueSeverity.Error);
            }
            else if (string.IsNullOrWhiteSpace(profile.Name) && string.IsNullOrWhiteSpace(profile.Ogrn))
            {
                result.Success = false;
                result.FailureCategory = ParseFailureCategory.Structural;
                result.AddIssue(
                    "Organization page parsed, but essential fields are empty",
                    "Name",
                    ParseIssueSeverity.Error);
            }
            else if (result.FieldsMissing.Count > 0)
            {
                // Не проваливаем весь parse из-за частичных полей: карточка
                // организации может реально не содержать телефон/ОКВЭДы.
                result.FailureCategory = ParseFailureCategory.None;
            }

            return result;
        }

        public static string BuildSearchUrl(string inn)
        {
            return "https://zakupki.gov.ru/epz/organization/search/results.html"
                   + $"?searchString={Uri.EscapeDataString(inn)}&morphology=on";
        }

        private static void Mark(ParseResult<CustomerProfile> result, string field, bool found)
        {
            result.MarkField(field, found);
            if (!found)
                result.AddIssue($"{field} was not extracted from organization page", field);
        }

        private static string? FindValue(HtmlDocument doc, params string[] labels)
        {
            foreach (var label in labels)
            {
                var value = FindValueByLabel(doc, label);
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return null;
        }

        private static string? FindValueByLabel(HtmlDocument doc, string label)
        {
            var normalizedLabel = Normalize(label);
            var nodes = doc.DocumentNode
                .Descendants()
                .Where(n => n.NodeType == HtmlNodeType.Element && !IsIgnored(n))
                .ToList();

            foreach (var node in nodes)
            {
                var text = CleanText(node.InnerText);
                if (string.IsNullOrWhiteSpace(text) || text.Length > 500)
                    continue;

                var normalized = Normalize(text);
                if (!normalized.Contains(normalizedLabel, StringComparison.OrdinalIgnoreCase))
                    continue;

                var sameNodeValue = ExtractValueFromSameText(text, label);
                if (IsUsefulValue(sameNodeValue, label))
                    return sameNodeValue;

                var siblingValue = FindSiblingValue(node);
                if (IsUsefulValue(siblingValue, label))
                    return siblingValue;

                var parentValue = FindValueInParent(node, text);
                if (IsUsefulValue(parentValue, label))
                    return parentValue;
            }

            return null;
        }

        private static string? ExtractValueFromSameText(string text, string label)
        {
            var idx = text.IndexOf(label, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;

            var rest = text[(idx + label.Length)..]
                .Trim(' ', ':', '-', '—', '\u00a0');
            return string.IsNullOrWhiteSpace(rest) ? null : rest;
        }

        private static string? FindSiblingValue(HtmlNode node)
        {
            var sibling = node.NextSibling;
            while (sibling != null)
            {
                if (sibling.NodeType == HtmlNodeType.Element)
                {
                    var text = CleanText(sibling.InnerText);
                    if (!string.IsNullOrWhiteSpace(text))
                        return text;
                }
                sibling = sibling.NextSibling;
            }
            return null;
        }

        private static string? FindValueInParent(HtmlNode node, string labelText)
        {
            var parent = node.ParentNode;
            if (parent == null) return null;

            var candidates = parent.ChildNodes
                .Where(c => c.NodeType == HtmlNodeType.Element && c != node)
                .Select(c => CleanText(c.InnerText))
                .Where(t => !string.IsNullOrWhiteSpace(t) && t != labelText)
                .ToList();

            return candidates.FirstOrDefault();
        }

        private static bool IsUsefulValue(string? value, string label)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var cleaned = CleanText(value);
            if (cleaned.Length < 2) return false;
            if (Normalize(cleaned) == Normalize(label)) return false;
            return true;
        }

        private static string? FindEmail(HtmlDocument doc)
        {
            var byLabel = FindValue(doc, "Адрес электронной почты", "Электронная почта", "Email", "E-mail");
            var email = ExtractEmail(byLabel);
            if (email != null) return email;

            return ExtractEmail(CleanText(doc.DocumentNode.InnerText));
        }

        private static string? ExtractEmail(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var match = Regex.Match(value, @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase);
            return match.Success ? match.Value : null;
        }

        private static List<string> FindOkveds(HtmlDocument doc)
        {
            // Парсим только внутри секции "Виды деятельности по ОКВЭД2",
            // иначе regex \d{2}\.\d{1,2}\.\d{1,2} ловит мусор: фрагменты дат,
            // номеров ИКУ, ОКАТО и т.п. Если секцию не нашли — возвращаем пусто.
            var text = CleanText(doc.DocumentNode.InnerText);
            var section = ExtractSection(text,
                "Виды деятельности по ОКВЭД2",
                "Виды деятельности",
                "ОКВЭД2",
                "ОКВЭД");
            if (string.IsNullOrEmpty(section))
                return [];

            return Regex.Matches(section, @"\b\d{2}(?:\.\d{1,2}){1,3}\b")
                .Select(m => m.Value)
                .Distinct()
                .Take(20)
                .ToList();
        }

        // Возвращает срез текста, начинающийся с первой найденной метки
        // и до следующей "крупной" метки или конца документа. Срез ограничен
        // 4000 символами — этого хватает на список ОКВЭДов даже с пояснениями.
        private static string? ExtractSection(string text, params string[] labels)
        {
            var normalized = Normalize(text);
            foreach (var label in labels)
            {
                var idx = normalized.IndexOf(Normalize(label), StringComparison.OrdinalIgnoreCase);
                if (idx < 0) continue;

                var sliceEnd = Math.Min(text.Length, idx + 4000);
                return text.Substring(idx, sliceEnd - idx);
            }
            return null;
        }

        private static List<string> FindIcoCodes(HtmlDocument doc)
        {
            var text = CleanText(doc.DocumentNode.InnerText);
            var labelIndex = Normalize(text).IndexOf("ику", StringComparison.OrdinalIgnoreCase);
            if (labelIndex < 0) return [];

            var slice = text[labelIndex..Math.Min(text.Length, labelIndex + 2000)];
            return Regex.Matches(slice, @"\b\d{20,36}\b")
                .Select(m => m.Value)
                .Distinct()
                .Take(20)
                .ToList();
        }

        private static DateTime? ParseDate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var match = Regex.Match(value, @"\b\d{2}\.\d{2}\.\d{4}\b");
            if (!match.Success) return null;

            return DateTime.TryParseExact(
                match.Value,
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed)
                ? parsed
                : null;
        }

        private static string? NormalizeDigits(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var digits = Regex.Replace(value, @"\D+", "");
            return string.IsNullOrWhiteSpace(digits) ? null : digits;
        }

        private static string? NormalizeTaxId(string? value, params int[] allowedLengths)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var groups = Regex.Matches(value, @"\d+")
                .Select(m => m.Value)
                .ToList();
            var exactGroup = groups.FirstOrDefault(g => allowedLengths.Contains(g.Length));
            if (exactGroup != null) return exactGroup;

            var digits = Regex.Replace(value, @"\D+", "");
            if (allowedLengths.Contains(digits.Length))
                return string.IsNullOrWhiteSpace(digits) ? null : digits;

            if (digits.Length == 19)
            {
                if (allowedLengths.Contains(10)) return digits[..10];
                if (allowedLengths.Contains(9)) return digits[10..];
            }

            if (digits.Length == 21)
            {
                if (allowedLengths.Contains(12)) return digits[..12];
                if (allowedLengths.Contains(9)) return digits[12..];
            }

            return null;
        }

        private static string? ToJson(List<string> values)
        {
            return values.Count == 0 ? null : JsonSerializer.Serialize(values);
        }

        private static string ToAbsoluteUrl(string href)
        {
            if (href.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return href;
            return "https://zakupki.gov.ru" + (href.StartsWith('/') ? href : "/" + href);
        }

        private static string CleanText(string raw) => GoszakupkiText.Clean(raw);

        private static string Normalize(string raw)
        {
            return CleanText(raw).Replace("ё", "е", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsIgnored(HtmlNode node)
        {
            return node.Name.Equals("script", StringComparison.OrdinalIgnoreCase)
                || node.Name.Equals("style", StringComparison.OrdinalIgnoreCase)
                || node.Name.Equals("noscript", StringComparison.OrdinalIgnoreCase);
        }
    }
}
