using HtmlAgilityPack;
using TenderAI.Core.Entities;
using TenderAI.Core.DTOs;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using TenderAI.Core.Constants;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    public class GoszakupkiParser
    {
        private readonly IReadOnlyList<IZakupkiTemplateParser> _templateParsers;

        public GoszakupkiParser()
            : this(ZakupkiTemplateParserCatalog.Create())
        {
        }

        internal GoszakupkiParser(IReadOnlyList<IZakupkiTemplateParser> templateParsers)
        {
            _templateParsers = templateParsers;
        }

        internal static void EnrichFrom44(Tender tender, HtmlDocument doc)
        {
            var sections = ExtractSections44(doc);
            if (sections.Count == 0) return;
            tender.Customer ??= new Customer();
            tender.TenderProcedure ??= new TenderProcedure();
            tender.ContractPrice ??= new ContractPrice();

            tender.Customer.Organization ??= FindSectionValue(sections,
                "Организация, осуществляющая размещение",
                "Заказчик",
                "Наименование заказчика",
                "Наименование организации");
            tender.Customer.Inn ??= NormalizeTaxId(FindSectionValue(sections,
                "ИНН",
                "Идентификационный номер налогоплательщика"), 10, 12)
                ?? ExtractInlineTaxValue223(doc, "ИНН");
            tender.Customer.Kpp ??= NormalizeTaxId(FindSectionValue(sections,
                "КПП",
                "Код причины постановки на учет"), 9)
                ?? ExtractInlineTaxValue223(doc, "КПП");
            tender.Customer.Ogrn ??= NormalizeTaxId(FindSectionValue(sections,
                "ОГРН",
                "Основной государственный регистрационный номер"), 13, 15)
                ?? ExtractInlineTaxValue223(doc, "ОГРН");
            tender.Customer.PostalAddress = FindSectionValue(sections,
                "Почтовый адрес",
                "Адрес для направления корреспонденции");
            tender.Customer.Location = FindSectionValue(sections,
                "Место нахождения",
                "Фактический адрес",
                "Адрес места нахождения");
            tender.Customer.ResponsiblePerson = FindSectionValue(sections,
                "Ответственное должностное лицо",
                "Контактное лицо",
                "Контакты",
                "Ответственный");
            tender.Customer.Email = FindSectionValue(sections,
                "Адрес электронной почты",
                "Электронная почта",
                "Email",
                "E-mail");
            tender.Customer.PhoneNumber = FindSectionValue(sections,
                "Номер контактного телефона",
                "Контактный телефон",
                "Телефон",
                "Номер телефона");
            tender.Customer.Fax = FindSectionValue(sections, "Факс");
            tender.Customer.Region = FindSectionValue(sections,
                "Регион",
                "Регион заказчика",
                "Субъект Российской Федерации");
            tender.Customer.AdditionalInformation = FindSectionValue(sections,
                "Дополнительная информация",
                "Дополнительные сведения");
            // ??= а не =: GoszakupkiSearchCardParser мог уже выставить RegionCode из карточки
            // поиска. Если на детальной странице нет поля "Регион", ResolveCode
            // вернёт null — плейн '=' затёр бы корректное значение карточки.
            // Финальный резолвинг (в т.ч. из адресов) делает ResolveTenderRegion ниже.
            tender.RegionCode ??= RegionMap.ResolveCode(tender.Customer.Region);

            tender.ContractPrice.StartPrice ??= ParseDecimal(
                FindSectionValue(sections,
                    "Начальная (максимальная) цена контракта",
                    "Начальная максимальная цена контракта",
                    "НМЦК",
                    "Цена контракта",
                    "Максимальное значение цены контракта"));
            tender.ContractPrice.Currency ??= FindSectionValue(sections, "Валюта", "Валюта контракта")
                ?? "РОССИЙСКИЙ РУБЛЬ";
            tender.ContractPrice.IKZ = FindSectionValue(sections,
                "Идентификационный код закупки (ИКЗ)",
                "ИКЗ",
                "Идентификационный код закупки");

            tender.TenderType ??= FindSectionValue(sections,
                "Способ определения поставщика (подрядчика, исполнителя)",
                "Способ определения поставщика",
                "Способ закупки",
                "Способ размещения закупки");
            tender.Stage ??= FindSectionValue(sections,
                "Этап закупки",
                "Статус закупки",
                "Состояние закупки");
            tender.Title ??= FindSectionValue(sections,
                "Наименование объекта закупки",
                "Объект закупки",
                "Наименование закупки")
                ?? tender.TenderType;

            tender.TenderProcedure.ApplicationStartAt = ParseDate(
                FindSectionValue(sections,
                    "Дата и время начала срока подачи заявок",
                    "Дата начала срока подачи заявок",
                    "Дата начала подачи заявок",
                    "Начало подачи заявок"));

            tender.TenderProcedure.ApplicationDeadline = ParseDate(
                FindSectionValue(sections,
                    "Дата и время окончания срока подачи заявок",
                    "Дата окончания срока подачи заявок",
                    "Дата окончания подачи заявок",
                    "Окончание подачи заявок",
                    "Дата и время окончания подачи заявок"));

            tender.TenderProcedure.ProposalDate = ParseDate(
                FindSectionValue(sections,
                    "Дата проведения процедуры подачи предложений о цене контракта либо о сумме цен единиц товара, работы, услуги",
                    "Дата проведения процедуры",
                    "Дата проведения аукциона",
                    "Дата проведения электронного аукциона"));

            tender.TenderProcedure.DeterminingSupplierTime = ParseDate(
                FindSectionValue(sections,
                    "Дата подведения итогов определения поставщика (подрядчика, исполнителя)",
                    "Дата подведения итогов",
                    "Дата и время подведения итогов"));

            // На 44-ФЗ "Место подведения итогов" обычно не указывается, оставляем null.
            // На 223-ФЗ парсится в EnrichFrom223 (тот же ключ через sections-словарь).
            tender.TenderProcedure.ResultsLocation ??= FindSectionValue(sections,
                "Место подведения итогов",
                "Место рассмотрения и оценки заявок",
                "Место проведения процедуры");

            // --- Электронная площадка + план-график ---
            var platformName = FindSectionValue(sections,
                "Наименование электронной площадки в информационно-телекоммуникационной сети «Интернет»",
                "Наименование электронной площадки",
                "Электронная площадка",
                "Площадка");
            var platformUrl = FindSectionValue(sections,
                "Адрес электронной площадки в информационно-телекоммуникационной сети «Интернет»",
                "Адрес электронной площадки",
                "Сайт электронной площадки");
            if (!string.IsNullOrEmpty(platformName) || !string.IsNullOrEmpty(platformUrl))
            {
                tender.ElectronicPlatform ??= new ElectronicPlatform();
                tender.ElectronicPlatform.Name ??= platformName;
                tender.ElectronicPlatform.Url ??= platformUrl;
            }
            tender.PlanGraphPosition ??= FindSectionValue(sections,
                "Сведения о связи с позицией плана-графика",
                "Связь с позицией плана-графика",
                "Связь с План графиком",
                "Позиция плана-графика");

            EnrichContractExecution44(tender, sections);
            EnrichFinancialAssurance44(tender, doc);
            EnrichParticipantRequirements44(tender, doc);
            EnrichContractConditions44(tender, sections);
            EnrichNationalRegime44(tender, doc);
            EnrichBidAssurance44(tender, sections);
            EnrichExecutionAssurance44(tender, sections);
            EnrichQualityWarranty44(tender, sections);
            EnrichBankingSupport44(tender, doc);
            ResolveTenderRegion(tender);
        }

        // Обеспечение заявки (44-ФЗ).
        // НЕ путать с обеспечением исполнения контракта — разные секции, разный смысл.
        // "Размер обеспечения заявки" может быть указан суммой ("217 000,00 РОССИЙСКИЙ РУБЛЬ")
        // или процентом ("2 %"). Различаем по наличию символа '%' в исходной строке.
        private static void EnrichBidAssurance44(Tender tender, Dictionary<string, string> sections)
        {
            var required = FindSectionValue(sections,
                "Требуется обеспечение заявки",
                "Обеспечение заявки",
                "Наличие обеспечения заявки");
            var amountRaw = FindSectionValue(sections,
                "Размер обеспечения заявки",
                "Сумма обеспечения заявки");
            var order = FindSectionValueContaining(sections, "Порядок внесения денежных средств в качестве обеспечения заявки");
            var bankDetails = FindSectionValueContaining(sections, "Реквизиты счета для учета операций со средствами");

            if (string.IsNullOrEmpty(required)
                && string.IsNullOrEmpty(amountRaw)
                && string.IsNullOrEmpty(order)
                && string.IsNullOrEmpty(bankDetails))
                return;

            tender.BidAssurance ??= new BidAssurance();
            tender.BidAssurance.Required ??= required switch
            {
                "Да" => true,
                "Нет" => false,
                _ => null
            };

            // Если в строке есть '%' — это процент, иначе — сумма.
            // ParseDecimal извлечёт число в обоих случаях.
            if (!string.IsNullOrEmpty(amountRaw))
            {
                var parsed = ParseDecimal(amountRaw);
                if (parsed.HasValue)
                {
                    if (amountRaw.Contains('%'))
                        tender.BidAssurance.Percent ??= parsed;
                    else
                        tender.BidAssurance.Amount ??= parsed;
                }
            }

            tender.BidAssurance.Order ??= order;
            tender.BidAssurance.BankDetails ??= bankDetails;
        }

        // Обеспечение исполнения контракта (44-ФЗ).
        private static void EnrichExecutionAssurance44(Tender tender, Dictionary<string, string> sections)
        {
            var required = FindSectionValue(sections,
                "Требуется обеспечение исполнения контракта",
                "Обеспечение исполнения контракта",
                "Наличие обеспечения исполнения контракта");
            var percentRaw = FindSectionValue(sections,
                "Размер обеспечения исполнения контракта",
                "Сумма обеспечения исполнения контракта");
            var order = FindSectionValueContaining(sections, "Порядок предоставления обеспечения исполнения контракта");
            var bankDetails = FindSectionValue(sections,
                "Платежные реквизиты для обеспечения исполнения контракта",
                "Реквизиты счета для обеспечения исполнения контракта");

            if (string.IsNullOrEmpty(required)
                && string.IsNullOrEmpty(percentRaw)
                && string.IsNullOrEmpty(order)
                && string.IsNullOrEmpty(bankDetails))
                return;

            tender.ExecutionAssurance ??= new ExecutionAssurance();
            tender.ExecutionAssurance.Required ??= required switch
            {
                "Да" => true,
                "Нет" => false,
                _ => null
            };
            tender.ExecutionAssurance.Percent ??= ParseDecimal(percentRaw);
            tender.ExecutionAssurance.Order ??= order;
            tender.ExecutionAssurance.BankDetails ??= bankDetails;
        }

        // Требования к гарантии качества товара, работы, услуги (44-ФЗ).
        private static void EnrichQualityWarranty44(Tender tender, Dictionary<string, string> sections)
        {
            var required = FindSectionValue(sections,
                "Требуется гарантия качества товара, работы, услуги",
                "Требуется гарантия качества",
                "Гарантия качества");
            var period = FindSectionValueContaining(sections, "Срок, на который предоставляется гарантия");
            var serviceInfo = FindSectionValueContaining(sections, "Информация о требованиях к гарантийному обслуживанию");
            var producer = FindSectionValue(sections,
                "Требования к гарантии производителя товара",
                "Требования к гарантии производителя");

            if (string.IsNullOrEmpty(required)
                && string.IsNullOrEmpty(period)
                && string.IsNullOrEmpty(serviceInfo)
                && string.IsNullOrEmpty(producer))
                return;

            tender.QualityWarranty ??= new QualityWarranty();
            tender.QualityWarranty.Required ??= required switch
            {
                "Да" => true,
                "Нет" => false,
                _ => null
            };
            tender.QualityWarranty.Period ??= period;
            tender.QualityWarranty.ServiceInfo ??= serviceInfo;
            tender.QualityWarranty.ProducerRequirements ??= producer;
        }

        // Банковское/казначейское сопровождение (44-ФЗ).
        // Особенность: секция без section__title, только section__info с одним предложением.
        // Якоримся на h2 заголовок блока.
        private static void EnrichBankingSupport44(Tender tender, HtmlDocument doc)
        {
            var section = doc.DocumentNode.SelectSingleNode(
                "//h2[contains(@class,'blockInfo__title') and contains(normalize-space(.),'банковском и (или) казначейском сопровождении')]"
                + "/following::section[contains(@class,'blockInfo__section')][1]");
            if (section == null) return;
            var info = section.SelectSingleNode(".//span[contains(@class,'section__info')]");
            if (info == null) return;
            var text = CleanText(info.InnerText);
            if (!string.IsNullOrWhiteSpace(text))
                tender.BankingSupport ??= text;
        }

        // Преимущества + требования к участникам + доп. информация (44-ФЗ).
        // Берём не из sections-словаря, потому что нужна структура (списки, numbered-section).
        private static void EnrichParticipantRequirements44(Tender tender, HtmlDocument doc)
        {
            var privilegesSection = FindSectionByTitle44(doc, "Преимущества");
            var requirementsSection = FindSectionByTitle44(doc, "Требования к участникам");
            // "Дополнительная информация" встречается в нескольких блоках на странице (Customer и Requirements).
            // Берём ту, что после "Требования к участникам", через followsBy XPath.
            var additionalSection = doc.DocumentNode.SelectSingleNode(
                "//section[contains(@class,'blockInfo__section')]"
                + "[.//span[contains(@class,'section__title') and contains(normalize-space(.),'Требования к участникам')]]"
                + "/following-sibling::section[contains(@class,'blockInfo__section')]"
                + "[.//span[contains(@class,'section__title') and contains(normalize-space(.),'Дополнительная информация')]][1]");

            string[]? privileges = null;
            string[]? requirements = null;
            string? additionalInfo = null;

            if (privilegesSection != null)
            {
                var info = privilegesSection.SelectSingleNode(".//span[contains(@class,'section__info')]");
                if (info != null)
                    privileges = SplitByLineBreaks(info)
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .ToArray();
            }

            if (requirementsSection != null)
            {
                // numbered-section блоки внутри requirements_participants
                var blocks = requirementsSection.SelectNodes(".//div[contains(@class,'numbered-section')]");
                if (blocks != null)
                {
                    requirements = blocks
                        .Select(b => b.SelectSingleNode(
                            ".//div[contains(@class,'numbered-section__text')]/span[contains(@class,'section__info')][1]"))
                        .Where(n => n != null)
                        .Select(n => CleanText(n!.InnerText))
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .ToArray();
                }
            }

            if (additionalSection != null)
            {
                var info = additionalSection.SelectSingleNode(".//span[contains(@class,'section__info')]");
                if (info != null)
                {
                    var text = CleanText(info.InnerText);
                    if (!string.IsNullOrWhiteSpace(text)) additionalInfo = text;
                }
            }

            if ((privileges?.Length ?? 0) == 0
                && (requirements?.Length ?? 0) == 0
                && string.IsNullOrEmpty(additionalInfo))
                return;

            tender.ParticipantRequirements ??= new ParticipantRequirements();
            tender.ParticipantRequirements.Privileges ??= privileges;
            tender.ParticipantRequirements.Requirements ??= requirements;
            tender.ParticipantRequirements.AdditionalInfo ??= additionalInfo;
        }

        // Условия контракта (44-ФЗ): место поставки + односторонний отказ.
        // Заголовки секций длинные → используем sections-словарь с substring-матчингом.
        private static void EnrichContractConditions44(Tender tender, Dictionary<string, string> sections)
        {
            // Места поставки и отказ имеют длинные многословные заголовки. Ищем по подстроке.
            var deliveryPlace = FindSectionValue(sections,
                    "Место поставки товара",
                    "Место выполнения работы",
                    "Место оказания услуги",
                    "Место доставки товара",
                    "Место поставки",
                    "Адрес поставки",
                    "Место поставки товара, выполнения работы или оказания услуги")
                ?? FindSectionValueContaining(sections, "Место поставки товара")
                ?? FindSectionValueContaining(sections, "Место выполнения работы")
                ?? FindSectionValueContaining(sections, "Место оказания услуги")
                ?? FindSectionValueContaining(sections, "Место доставки товара")
                ?? FindSectionValueContaining(sections, "Место поставки");
            deliveryPlace = NormalizeDeliveryPlace(deliveryPlace);
            var refusalRaw = FindSectionValueContaining(sections, "одностороннего отказа от исполнения контракта");

            if (string.IsNullOrEmpty(deliveryPlace) && string.IsNullOrEmpty(refusalRaw))
                return;

            tender.ContractConditions ??= new ContractConditions();
            tender.ContractConditions.DeliveryPlace ??= deliveryPlace;
            tender.ContractConditions.UnilateralRefusal ??= refusalRaw switch
            {
                "Да" => true,
                "Нет" => false,
                _ => null
            };
        }

        private static string? NormalizeDeliveryPlace(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            var text = CleanText(raw);
            if (string.IsNullOrWhiteSpace(text)) return null;

            text = DeduplicateDelimitedFragments(text);
            text = CollapseRepeatedWholeValue(text);
            return NullIfEmpty(text);
        }

        private static string DeduplicateDelimitedFragments(string value)
        {
            var parts = Regex.Split(value, @"\s*(?:;|\r?\n|\u2028|\u2029)\s*")
                .Select(p => CleanText(p))
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToList();
            if (parts.Count <= 1) return value;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var unique = new List<string>();
            foreach (var part in parts)
            {
                var key = NormalizeDeliveryPlaceFragment(part);
                if (seen.Add(key))
                    unique.Add(part);
            }

            return string.Join("; ", unique);
        }

        private static string CollapseRepeatedWholeValue(string value)
        {
            var text = CleanText(value);

            // Иногда ЕИС отдаёт один и тот же адрес подряд без разделителей:
            // "г Москва, ул X, д. 1 г Москва, ул X, д. 1". Ищем минимальный
            // повторяющийся префикс и схлопываем только точное повторение.
            for (var len = 12; len <= text.Length / 2; len++)
            {
                if (len < text.Length
                    && !char.IsWhiteSpace(text[len])
                    && !char.IsPunctuation(text[len]))
                    continue;

                var candidate = text[..len].Trim(' ', ',', ';');
                if (candidate.Length < 12) continue;
                if (ConsumesWholeRepeatedValue(text, candidate))
                    return candidate;
            }

            return text;
        }

        private static bool ConsumesWholeRepeatedValue(string text, string candidate)
        {
            var pos = 0;
            var repetitions = 0;

            while (pos < text.Length)
            {
                while (pos < text.Length && IsDeliveryPlaceSeparator(text[pos]))
                    pos++;
                if (pos >= text.Length) break;

                if (!text.AsSpan(pos).StartsWith(candidate.AsSpan(), StringComparison.OrdinalIgnoreCase))
                    return false;

                pos += candidate.Length;
                repetitions++;
            }

            return repetitions > 1;
        }

        private static bool IsDeliveryPlaceSeparator(char c)
        {
            return char.IsWhiteSpace(c) || c is ';' or ',';
        }

        private static string NormalizeDeliveryPlaceFragment(string value)
        {
            var text = HtmlEntity.DeEntitize(value ?? string.Empty)
                .Replace('ё', 'е')
                .ToLowerInvariant();
            text = Regex.Replace(text, @"[.,;:()\[\]""'«»\-–—/\\]+", " ");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        // Применение национального режима по ст. 14 (44-ФЗ) — длинный текст.
        private static void EnrichNationalRegime44(Tender tender, HtmlDocument doc)
        {
            var section = FindSectionByTitle44(doc, "Применение национального режима");
            if (section == null) return;
            var info = section.SelectSingleNode(".//span[contains(@class,'section__info')]");
            if (info == null) return;
            var text = CleanText(info.InnerText);
            if (!string.IsNullOrWhiteSpace(text))
                tender.NationalRegime ??= text;
        }

        private static HtmlNode? FindSectionByTitle44(HtmlDocument doc, string titleSubstring) =>
            doc.DocumentNode.SelectSingleNode(
                "//section[contains(@class,'blockInfo__section')]"
                + $"[.//span[contains(@class,'section__title') and contains(normalize-space(.),'{titleSubstring}')]]");

        // sections-словарь ключ — полный заголовок секции, иногда длинный.
        // Этот helper ищет первый ключ, содержащий подстроку.
        private static string? FindSectionValue(Dictionary<string, string> sections, params string[] aliases)
        {
            if (sections.Count == 0 || aliases.Length == 0) return null;

            foreach (var alias in aliases)
            {
                foreach (var kv in sections)
                    if (kv.Key.Equals(alias, StringComparison.OrdinalIgnoreCase))
                        return kv.Value;
            }

            foreach (var alias in aliases)
            {
                var normalizedAlias = NormalizeSectionTitle(alias);
                if (normalizedAlias.Length == 0) continue;

                foreach (var kv in sections)
                    if (NormalizeSectionTitle(kv.Key) == normalizedAlias)
                        return kv.Value;
            }

            foreach (var alias in aliases)
            {
                var normalizedAlias = NormalizeSectionTitle(alias);
                if (normalizedAlias.Length == 0) continue;

                foreach (var kv in sections)
                {
                    var normalizedKey = NormalizeSectionTitle(kv.Key);
                    if (normalizedKey.Contains(normalizedAlias, StringComparison.Ordinal)
                        || normalizedAlias.Contains(normalizedKey, StringComparison.Ordinal))
                        return kv.Value;
                }
            }

            return null;
        }

        private static string? FindSectionValueContaining(Dictionary<string, string> sections, string substring)
        {
            foreach (var kv in sections)
                if (kv.Key.Contains(substring, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            return null;
        }

        private static string NormalizeSectionTitle(string raw)
        {
            var text = HtmlEntity.DeEntitize(raw ?? string.Empty)
                .Replace('ё', 'е')
                .ToLowerInvariant();

            text = Regex.Replace(text, @"\([^)]*\)", " ");
            text = Regex.Replace(text, @"\b(дата\s+и\s+время|срока|по\s+местному\s+времени\s+заказчика)\b", " ");
            text = Regex.Replace(text, @"[^а-яa-z0-9]+", " ");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        private static string? NormalizeTaxId(string? raw, params int[] allowedLengths)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var groups = Regex.Matches(raw, @"\d+")
                .Select(m => m.Value)
                .ToList();
            var exactGroup = groups.FirstOrDefault(g => allowedLengths.Contains(g.Length));
            if (exactGroup != null) return exactGroup;

            var digits = Regex.Replace(raw, @"\D+", "");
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

            if (allowedLengths.Length == 0)
                return string.IsNullOrWhiteSpace(digits) ? null : digits;

            return null;
        }

        private static string? ExtractInlineTaxValue223(HtmlDocument doc, string label)
        {
            var labelNode = doc.DocumentNode
                .Descendants()
                .FirstOrDefault(n =>
                    n.NodeType == HtmlNodeType.Element
                    && n.GetAttributeValue("class", "").Contains("common-text__value--gray")
                    && CleanText(n.InnerText).Equals(label, StringComparison.OrdinalIgnoreCase));

            var valueNode = labelNode?.ParentNode
                ?.ChildNodes
                .FirstOrDefault(n =>
                    n.NodeType == HtmlNodeType.Element
                    && n != labelNode
                    && n.GetAttributeValue("class", "").Contains("common-text__value"));

            var lengths = label.Equals("ИНН", StringComparison.OrdinalIgnoreCase)
                ? [10, 12]
                : label.Equals("КПП", StringComparison.OrdinalIgnoreCase)
                    ? [9]
                    : label.Equals("ОГРН", StringComparison.OrdinalIgnoreCase)
                        ? [13, 15]
                        : Array.Empty<int>();
            return NormalizeTaxId(valueNode == null ? null : CleanText(valueNode.InnerText), lengths);
        }

        // Делит содержимое <span> по тегам <br>. Возвращает массив очищенных строк.
        // Альтернатива InnerText.Split() — она склеивает <br> в пробел и теряет разделитель.
        private static IEnumerable<string> SplitByLineBreaks(HtmlNode node)
        {
            var sb = new StringBuilder();
            foreach (var child in node.DescendantsAndSelf())
            {
                if (child.Name == "br")
                {
                    var s = CleanText(sb.ToString());
                    if (!string.IsNullOrWhiteSpace(s)) yield return s;
                    sb.Clear();
                }
                else if (child.NodeType == HtmlNodeType.Text)
                {
                    sb.Append(child.InnerText);
                }
            }
            var tail = CleanText(sb.ToString());
            if (!string.IsNullOrWhiteSpace(tail)) yield return tail;
        }

        // Сроки исполнения контракта (44-ФЗ).
        // Поля: Дата начала исполнения (text), Срок исполнения (date), Закупка за счёт собственных средств.
        // Description — длинный вводный текст без section__title, для MVP не извлекаем (можем добавить позже).
        private static void EnrichContractExecution44(Tender tender, Dictionary<string, string> sections)
        {
            var startDescRaw = FindSectionValue(sections,
                "Дата начала исполнения контракта",
                "Начало исполнения контракта");
            var endDateRaw = FindSectionValue(sections,
                "Срок исполнения контракта",
                "Дата окончания исполнения контракта",
                "Окончание исполнения контракта");
            var ownFundsRaw = FindSectionValue(sections,
                "Закупка за счет собственных средств организации",
                "Закупка за счет собственных средств");

            if (string.IsNullOrEmpty(startDescRaw)
                && string.IsNullOrEmpty(endDateRaw)
                && string.IsNullOrEmpty(ownFundsRaw))
                return;

            tender.ContractExecution ??= new ContractExecution();
            // Если "Дата начала" — конкретная дата, кладём в StartDate; иначе в StartDescription.
            if (!string.IsNullOrEmpty(startDescRaw))
            {
                var parsed = ParseDate(startDescRaw);
                if (parsed.HasValue)
                    tender.ContractExecution.StartDate ??= parsed;
                else
                    tender.ContractExecution.StartDescription ??= startDescRaw;
            }
            tender.ContractExecution.EndDate ??= ParseDate(endDateRaw);
            tender.ContractExecution.IsOwnFunds ??= ownFundsRaw switch
            {
                "Да" => true,
                "Нет" => false,
                _ => null
            };
        }

        // Финансовое обеспечение (44-ФЗ) — 3 таблицы с одинаковой структурой:
        //   "Финансовое обеспечение закупки (всего)" → category "total"
        //   "За счет внебюджетных средств"          → category "extrabudgetary"
        //   "Детализация по кодам видов расходов"   → category "kvr-<код>"
        //
        // Заголовок таблицы — ряд <th> с текстом "На 2026 год", "На 2027 год", ..., "На Последующие годы", "Всего".
        // Данные — ряды <tr> с <td>; первый <td> может быть служебным (пустой/код видов расходов).
        //
        // Если в БД уже есть записи для тендера — пересоздаём (lifecycle привязан к тендеру).
        private static void EnrichFinancialAssurance44(Tender tender, HtmlDocument doc)
        {
            // Находим секцию с заголовком "Финансовое обеспечение закупки (всего)" и идём от неё.
            var totalSection = doc.DocumentNode.SelectSingleNode(
                "//section[contains(@class,'blockInfo__section')]"
                + "[.//span[contains(@class,'section__title') and contains(normalize-space(.),'Финансовое обеспечение закупки (всего)')]]");
            if (totalSection == null) return;

            var items = new List<FinancialAssuranceItem>();
            ParseFinancialTable44(totalSection, "total", items, tender);

            // "За счёт внебюджетных средств" — отдельная секция, идёт после.
            // Селектор по тексту section__title (структура такая же).
            var extraSection = doc.DocumentNode.SelectSingleNode(
                "//section[contains(@class,'blockInfo__section')]"
                + "[.//span[contains(@class,'section__title') and contains(normalize-space(.),'За счет внебюджетных средств')]]");
            if (extraSection != null)
                ParseFinancialTable44(extraSection, "extrabudgetary", items, tender);

            // Детализация по КВР — табличка с первой колонкой "Код видов расходов".
            // На странице ея заголовок ИЛИ section__title содержит "Детализация по кодам видов расходов".
            var kvrSection = doc.DocumentNode.SelectSingleNode(
                "//section[contains(@class,'blockInfo__section')]"
                + "[.//span[contains(@class,'section__title') and contains(normalize-space(.),'Детализация по кодам видов расходов')]]");
            if (kvrSection != null)
                ParseFinancialKvrTable44(kvrSection, items, tender);

            if (items.Count > 0)
            {
                // Простая стратегия: если уже есть данные — заменяем (idempotent для повторных парсингов).
                tender.FinancialAssurance.Clear();
                foreach (var item in items)
                    tender.FinancialAssurance.Add(item);
            }
        }

        // Парсит таблицу с одним рядом данных: "Финансовое обеспечение всего" / "Внебюджетные".
        // Колонки: [возможно служебная] | На 2026 | На 2027 | На 2028 | На Последующие | Всего
        // "Всего" игнорируем (можно посчитать суммой), храним только годы.
        private static void ParseFinancialTable44(
            HtmlNode section, string category,
            List<FinancialAssuranceItem> items, Tender tender)
        {
            var table = section.SelectSingleNode(".//table[contains(@class,'blockInfo__table')]");
            if (table == null) return;

            var headers = table.SelectNodes(".//tr[1]/th");
            var dataRow = table.SelectNodes(".//tr[position()>1]")?.FirstOrDefault();
            if (headers == null || dataRow == null) return;

            var cells = dataRow.SelectNodes("./td");
            if (cells == null) return;

            // Сопоставляем заголовок → ячейка.
            var pairs = Math.Min(headers.Count, cells.Count);
            for (int i = 0; i < pairs; i++)
            {
                var headerText = CleanText(headers[i].InnerText);
                if (headerText.Contains("Всего", StringComparison.OrdinalIgnoreCase)) continue;
                var year = ExtractYearFromHeader(headerText);
                if (!year.HasValue && !headerText.Contains("Последующие", StringComparison.OrdinalIgnoreCase)) continue;

                var amount = ParseDecimal(cells[i].InnerText);
                if (!amount.HasValue) continue;

                items.Add(new FinancialAssuranceItem
                {
                    // Id НЕ задаём вручную: ключ store-generated (ValueGeneratedOnAdd).
                    // Предустановка Guid → EF считает строку существующей → шлёт UPDATE
                    // по несуществующему Id → DbUpdateConcurrencyException и откат всего батча.
                    TenderId = tender.Id,
                    Category = category,
                    Year = year,    // null для "Последующие годы"
                    Amount = amount.Value
                });
            }
        }

        // Таблица КВР: первая колонка — код расхода (например "244"), остальные — годы.
        private static void ParseFinancialKvrTable44(
            HtmlNode section, List<FinancialAssuranceItem> items, Tender tender)
        {
            var table = section.SelectSingleNode(".//table[contains(@class,'blockInfo__table')]");
            if (table == null) return;

            var headers = table.SelectNodes(".//tr[1]/th");
            var dataRows = table.SelectNodes(".//tr[position()>1]");
            if (headers == null || dataRows == null) return;

            foreach (var row in dataRows)
            {
                var cells = row.SelectNodes("./td");
                if (cells == null || cells.Count < 2) continue;

                var code = CleanText(cells[0].InnerText);
                if (string.IsNullOrEmpty(code)) continue;
                if (code.Equals("Итого", StringComparison.OrdinalIgnoreCase)) continue;

                var category = $"kvr-{code}";
                var pairs = Math.Min(headers.Count, cells.Count);
                for (int i = 1; i < pairs; i++)
                {
                    var headerText = CleanText(headers[i].InnerText);
                    if (headerText.Contains("Всего", StringComparison.OrdinalIgnoreCase)) continue;
                    var year = ExtractYearFromHeader(headerText);
                    if (!year.HasValue && !headerText.Contains("Последующие", StringComparison.OrdinalIgnoreCase)) continue;

                    var amount = ParseDecimal(cells[i].InnerText);
                    if (!amount.HasValue) continue;

                    items.Add(new FinancialAssuranceItem
                    {
                        // Id store-generated — не задаём (см. ParseFinancialTable44).
                        TenderId = tender.Id,
                        Category = category,
                        Year = year,
                        Amount = amount.Value
                    });
                }
            }
        }

        // "На 2026 год, ₽" → 2026
        private static int? ExtractYearFromHeader(string header)
        {
            var m = Regex.Match(header, @"\b(20\d{2})\b");
            return m.Success && int.TryParse(m.Groups[1].Value, out var y) ? y : null;
        }

        internal static void EnrichFrom223(Tender tender, HtmlDocument doc)
        {
            var sections = ExtractSections223(doc);
            if (sections.Count == 0) return;
            tender.Customer ??= new Customer();
            tender.TenderProcedure ??= new TenderProcedure();
            tender.ContractPrice ??= new ContractPrice();

            // --- Customer ---
            tender.Customer.Organization = FindSectionValue(sections,
                "Наименование организации",
                "Заказчик",
                "Наименование заказчика",
                "Организатор");
            tender.Customer.Inn ??= NormalizeTaxId(FindSectionValue(sections,
                "ИНН",
                "Идентификационный номер налогоплательщика"), 10, 12)
                ?? ExtractInlineTaxValue223(doc, "ИНН");
            tender.Customer.Kpp ??= NormalizeTaxId(FindSectionValue(sections,
                "КПП",
                "Код причины постановки на учет"), 9)
                ?? ExtractInlineTaxValue223(doc, "КПП");
            tender.Customer.Ogrn ??= NormalizeTaxId(FindSectionValue(sections,
                "ОГРН",
                "Основной государственный регистрационный номер"), 13, 15)
                ?? ExtractInlineTaxValue223(doc, "ОГРН");
            tender.Customer.Location = FindSectionValue(sections,
                "Место нахождения",
                "Фактический адрес",
                "Адрес места нахождения");
            tender.Customer.PostalAddress = FindSectionValue(sections,
                "Почтовый адрес",
                "Адрес для направления корреспонденции");
            tender.Customer.ResponsiblePerson = FindSectionValue(sections,
                "Контактное лицо",
                "Контакты",
                "Ответственное лицо");
            tender.Customer.Email = FindSectionValue(sections,
                "Адрес электронной почты",
                "Электронная почта",
                "Email",
                "E-mail");
            tender.Customer.PhoneNumber = FindSectionValue(sections,
                "Контактный телефон",
                "Телефон",
                "Номер телефона");
            // Region в 223-ФЗ часто не отдельное поле: ниже выводим его из адресов.

            // --- Title и TenderType ---
            tender.TenderType = FindSectionValue(sections,
                "Способ осуществления закупки",
                "Способ закупки",
                "Способ размещения закупки");
            tender.Title = FindSectionValue(sections,
                "Наименование закупки",
                "Объект закупки",
                "Предмет закупки") ?? tender.TenderType;

            // --- Stage из шапки ---
            var stageNode = doc.DocumentNode
                .SelectSingleNode("//*[contains(@class,'registry-entry__header-mid__title')]");
            tender.Stage = stageNode?.InnerText.Trim();

            // --- ContractPrice ---
            var priceNode = doc.DocumentNode
                .SelectSingleNode("//div[@class='price-block__value']");
            tender.ContractPrice.StartPrice = ParseDecimal(priceNode != null ? HtmlEntity.DeEntitize(priceNode.InnerText) : null);
            tender.ContractPrice.Currency = "РОССИЙСКИЙ РУБЛЬ";
            // IKZ → null (нет в 223-ФЗ)

            // --- Даты ---
            tender.TenderProcedure.ApplicationStartAt = ParseDate(
                FindSectionValue(sections,
                    "Дата начала срока подачи заявок",
                    "Дата начала подачи заявок",
                    "Начало подачи заявок"));

            tender.TenderProcedure.ApplicationDeadline = ParseDate(
                FindSectionValue(sections,
                    "Дата и время окончания срока подачи заявок (по местному времени заказчика)",
                    "Дата и время окончания срока подачи заявок",
                    "Дата окончания срока подачи заявок",
                    "Дата окончания подачи заявок",
                    "Окончание подачи заявок"));

            tender.TenderProcedure.DeterminingSupplierTime = ParseDate(
                FindSectionValue(sections,
                    "Дата подведения итогов",
                    "Дата и время подведения итогов"));
            tender.TenderProcedure.ResultsLocation = FindSectionValue(sections,
                "Место подведения итогов",
                "Место рассмотрения и оценки заявок",
                "Место проведения процедуры");
            // ProposalDate → null (нет в 223-ФЗ)
            if (tender.TenderProcedure.ApplicationStartAt == null
            && tender.TenderProcedure.ApplicationDeadline == null
            && tender.TenderProcedure.DeterminingSupplierTime == null
            && tender.TenderProcedure.ProposalDate == null
            && string.IsNullOrEmpty(tender.TenderProcedure.ResultsLocation))
            {
                tender.TenderProcedure = null;
            }

            // --- Электронная площадка ---
            var platformName = FindSectionValue(sections,
                "Наименование электронной площадки в информационно-телекоммуникационной сети «Интернет»",
                "Наименование электронной площадки",
                "Электронная площадка",
                "Площадка");
            var platformUrl = FindSectionValue(sections,
                "Адрес электронной площадки в информационно-телекоммуникационной сети «Интернет»",
                "Адрес электронной площадки",
                "Сайт электронной площадки");
            if (!string.IsNullOrEmpty(platformName) || !string.IsNullOrEmpty(platformUrl))
            {
                tender.ElectronicPlatform ??= new ElectronicPlatform();
                tender.ElectronicPlatform.Name ??= platformName;
                tender.ElectronicPlatform.Url ??= platformUrl;
            }
            // PlanGraphPosition → null (в 223-ФЗ другая концепция — план закупки, не план-график)
            ResolveTenderRegion(tender);
        }

        private static void ResolveTenderRegion(Tender tender)
        {
            var code = RegionMap.ResolveCode(tender.Customer?.Region)
                ?? RegionMap.ResolveCodeFromText(
                    tender.Customer?.Region,
                    tender.ContractConditions?.DeliveryPlace,
                    tender.Customer?.PostalAddress,
                    tender.Customer?.Location,
                    tender.TenderProcedure?.ResultsLocation);

            if (code == null) return;

            tender.RegionCode = code;
            tender.Customer ??= new Customer();
            tender.Customer.Region ??= RegionMap.GetName(code);
        }


        public void EnrichTender(Tender tender, string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            ResolveTemplateParser(tender, doc).EnrichTender(tender, doc);

            // UpdatedAt всегда перезаписывается из шапки — это сигнал "изменился ли тендер".
            var updated = ExtractUpdatedAtFromDoc(doc);
            if (updated != null) tender.UpdatedAt = updated;
        }

        // Публичный API для UpdateCheckJob — извлекает только дату "Обновлено" из шапки.
        public DateTime? ExtractUpdatedAt(string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            return ExtractUpdatedAtFromDoc(doc);
        }

        // ---------------- Извлечение лотов ----------------

        // Для 223-ФЗ парсит таблицу с lot-list.html.
        // Для 44-ФЗ синтезирует один лот из данных Tender и обогащает
        // деталями объекта закупки из таблицы purchaseObjectTruTable на common-info.
        public List<TenderLot> ExtractLots(Tender tender, string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            return ResolveTemplateParser(tender, doc).ExtractLots(tender, doc);
        }

        private IZakupkiTemplateParser ResolveTemplateParser(Tender tender, HtmlDocument doc)
        {
            foreach (var parser in _templateParsers)
                if (parser.CanHandle(tender, doc))
                    return parser;

            return _templateParsers.First(p => p.Template == ZakupkiTemplate.FortyFourEa20);
        }

        private IZakupkiTemplateParser ResolveDocumentsParser(string? lawType)
        {
            return lawType == "223-ФЗ"
                ? _templateParsers.First(p => p.Template == ZakupkiTemplate.TwoTwentyThreeCommon)
                : _templateParsers.First(p => p.Template == ZakupkiTemplate.FortyFourEa20);
        }

        internal static List<TenderLot> ExtractLots223(Tender tender, HtmlDocument doc)
        {
            var result = new List<TenderLot>();
            // На странице lot-list первая <table class="table mb-0"> — это список лотов.
            // Внутри tbody: tr (видимые лоты) + tr.hidden-tr (раскрывающаяся доп.инфа по критериям).
            var rows = doc.DocumentNode.SelectNodes(
                "//table[contains(@class,'table') and contains(@class,'mb-0')][1]"
                + "/tbody/tr[not(contains(@class,'hidden-tr'))]");
            if (rows == null) return result;

            foreach (var row in rows)
            {
                var cells = row.SelectNodes("./td");
                if (cells == null || cells.Count < 5) continue;

                var link = cells[0].SelectSingleNode(".//a");
                var rawHeader = HtmlEntity.DeEntitize(link?.InnerText ?? cells[0].InnerText).Trim();
                var (number, title) = ParseLotHeader(rawHeader);

                var lotExternalId = ExtractLotIdFromHref(link?.GetAttributeValue("href", ""));

                var centralizedText = HtmlEntity.DeEntitize(cells[1].InnerText).Trim();
                bool? isCentralized = centralizedText switch
                {
                    "Да" => true,
                    "Нет" => false,
                    _ => null
                };

                var priceText = HtmlEntity.DeEntitize(cells[2].InnerText).Trim();
                var startPrice = ParseDecimal(priceText);
                var currency = priceText.Contains('₽') ? "РОССИЙСКИЙ РУБЛЬ" : null;

                var (okpdCode, okpdDesc) = SplitCodeAndDesc(cells[3].InnerText);
                var (okvedCode, okvedDesc) = SplitCodeAndDesc(cells[4].InnerText);

                result.Add(new TenderLot
                {
                    Id = Guid.NewGuid(),
                    TenderId = tender.Id,
                    LotNumber = number ?? result.Count + 1,
                    LotExternalId = lotExternalId,
                    Title = title,
                    StartPrice = startPrice,
                    Currency = currency,
                    IsCentralized = isCentralized,
                    OkpdCode = okpdCode,
                    OkpdDescription = okpdDesc,
                    OkvedCode = okvedCode,
                    OkvedDescription = okvedDesc,
                    CreatedAt = DateTime.UtcNow
                });
            }
            return result;
        }

        internal static TenderLot SynthesizeLot44(Tender tender, HtmlDocument doc)
        {
            // У 44-ФЗ ea20 нет отдельной страницы лотов — синтезируем 1 лот.
            // Базовые поля берём из метаданных тендера; детали (ОКПД, Unit, Quantity,
            // PricePerUnit, DetailedDescription) дублируем из первой строки объекта закупки
            // для совместимости со старым UI. Все строки объекта закупки кладём в
            // TenderLot.PurchaseObjects.
            var lot = new TenderLot
            {
                Id = Guid.NewGuid(),
                TenderId = tender.Id,
                LotNumber = 1,
                LotExternalId = null,
                Title = tender.Title,
                StartPrice = tender.ContractPrice?.StartPrice,
                Currency = tender.ContractPrice?.Currency,
                IsCentralized = null,
                OkpdCode = null,
                OkpdDescription = null,
                OkvedCode = null,
                OkvedDescription = null,
                CreatedAt = DateTime.UtcNow
            };

            // На странице несколько таблиц с blockInfo__table+tableBlock (финансовое обеспечение и др.).
            // Отличаем "Объект закупки" по уникальному заголовку "Код позиции" в thead.
            var rows = doc.DocumentNode.SelectNodes(
                "//table[contains(@class,'blockInfo__table') and contains(@class,'tableBlock')"
                + " and .//th[contains(normalize-space(.),'Код позиции')]]"
                + "/tbody[contains(@class,'tableBlock__body')]"
                + "/tr[not(contains(@class,'hidden-tr'))]");
            if (rows == null) return lot;

            var position = 1;
            foreach (var row in rows)
            {
                var purchaseObject = ExtractPurchaseObject44(lot, row, position++);
                if (purchaseObject == null) continue;

                lot.PurchaseObjects.Add(purchaseObject);
                if (lot.PurchaseObjects.Count == 1)
                    CopyPurchaseObjectToLegacyLotFields(lot, purchaseObject);
            }

            return lot;
        }

        private static TenderPurchaseObject? ExtractPurchaseObject44(TenderLot lot, HtmlNode row, int positionNumber)
        {
            var cells = row.SelectNodes("./td");
            // Ожидаемая структура: [chevron, код, наименование, ед.изм, кол-во, цена, стоимость]
            if (cells == null || cells.Count < 6) return null;

            var nameCell = cells[2];
            var (mainTitle, characteristics) = ExtractNameAndCharacteristics(nameCell);

            return new TenderPurchaseObject
            {
                Id = Guid.NewGuid(),
                TenderId = lot.TenderId,
                TenderLotId = lot.Id,
                PositionNumber = positionNumber,
                OkpdCode = ExtractOkpdFromCodeCell(cells[1]),
                KtruCode = ExtractKtruFromCodeCell(cells[1]),
                Name = NullIfEmpty(mainTitle),
                Unit = NullIfEmpty(CleanText(cells[3].InnerText)),
                Quantity = ParseDecimal(cells[4].InnerText),
                PricePerUnit = ParseDecimal(cells[5].InnerText),
                Cost = cells.Count > 6 ? ParseDecimal(cells[6].InnerText) : null,
                DetailedDescription = NullIfEmpty(characteristics),
                HasNationalRegime = HasNationalRegimeIcon(cells[1]),
                CreatedAt = DateTime.UtcNow
            };
        }

        private static void CopyPurchaseObjectToLegacyLotFields(TenderLot lot, TenderPurchaseObject purchaseObject)
        {
            if (!string.IsNullOrEmpty(purchaseObject.Name))
                lot.Title = purchaseObject.Name;

            lot.OkpdCode = purchaseObject.OkpdCode;
            lot.OkpdDescription = purchaseObject.OkpdDescription;
            lot.Unit = purchaseObject.Unit;
            lot.Quantity = purchaseObject.Quantity;
            lot.PricePerUnit = purchaseObject.PricePerUnit;
            lot.DetailedDescription = purchaseObject.DetailedDescription;
            lot.HasNationalRegime = purchaseObject.HasNationalRegime;
        }

        // "32.50.50.190 <br> <a>32.50.50.190-00002876</a>" → "32.50.50.190" (ОКПД2 без КТРУ-суффикса)
        private static string? ExtractOkpdFromCodeCell(HtmlNode cell)
        {
            foreach (var child in cell.ChildNodes)
            {
                if (child.NodeType != HtmlNodeType.Text) continue;
                var t = CleanText(child.InnerText);
                if (Regex.IsMatch(t, @"^\d+\.\d+(\.\d+)*$"))
                    return t;
            }
            return null;
        }

        // В той же ячейке часто есть ссылка на КТРУ:
        // "32.50.50.190-00002876". Это уже не ОКПД2, но полезно сохранить отдельно.
        private static string? ExtractKtruFromCodeCell(HtmlNode cell)
        {
            var links = cell.SelectNodes(".//a");
            if (links == null) return null;

            foreach (var link in links)
            {
                var t = CleanText(link.InnerText);
                if (Regex.IsMatch(t, @"^\d+\.\d+(\.\d+)*-\d+$"))
                    return t;
            }
            return null;
        }

        // Нац. режим: в ячейке кода позиции есть div.help-icon, у которого в data-tooltip
        // текст про запрет/ограничение закупки импортных товаров.
        private static bool HasNationalRegimeIcon(HtmlNode codeCell)
        {
            var icons = codeCell.SelectNodes(".//div[contains(@class,'help-icon')]");
            if (icons == null) return false;
            foreach (var icon in icons)
            {
                var tooltip = HtmlEntity.DeEntitize(icon.GetAttributeValue("data-tooltip", ""));
                // Только запрет/ограничение допуска иностранных товаров (нац. режим, ст. 14).
                // «Преимущества» (УИС, организациям инвалидов, СМП) сюда НЕ относятся —
                // это льготы категориям поставщиков, не ограничение импорта; раньше
                // давали ложные срабатывания.
                if (tooltip.Contains("запрет", StringComparison.OrdinalIgnoreCase)
                    || tooltip.Contains("ограничен", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // Делит ячейку с названием на (main title, characteristics).
        // HTML вида:
        //   "Облучатель ультрафиолетовый бактерицидный
        //    <div class='section__title'>
        //      <span class='font-weight-bold'>Бактерицидная эффективность</span> Не менее 99,9% <br>
        //      ...
        //    </div>"
        // → ("Облучатель ультрафиолетовый бактерицидный",
        //    "Бактерицидная эффективность: Не менее 99,9%. Работа в присутствии людей: Да.")
        private static (string? title, string? characteristics) ExtractNameAndCharacteristics(HtmlNode cell)
        {
            var charsBlock = cell.SelectSingleNode(".//div[contains(@class,'section__title')]");
            string? title;
            if (charsBlock == null)
            {
                title = NullIfEmpty(CleanText(cell.InnerText));
                return (title, null);
            }

            // Title — текст до charsBlock
            var titleSb = new StringBuilder();
            foreach (var child in cell.ChildNodes)
            {
                if (child == charsBlock) break;
                titleSb.Append(child.InnerText);
            }
            title = NullIfEmpty(CleanText(titleSb.ToString()));

            // Characteristics — конвертация bold-label + текст в "Label: value. "
            var chSb = new StringBuilder();
            foreach (var child in charsBlock.ChildNodes)
            {
                if (child.Name == "span" && child.GetAttributeValue("class", "").Contains("font-weight-bold"))
                {
                    if (chSb.Length > 0 && !chSb.ToString().TrimEnd().EndsWith('.')) chSb.Append(". ");
                    else if (chSb.Length > 0) chSb.Append(' ');
                    chSb.Append(CleanText(child.InnerText));
                    chSb.Append(": ");
                }
                else
                {
                    var t = CleanText(child.InnerText);
                    if (!string.IsNullOrEmpty(t)) chSb.Append(t);
                }
            }
            var chars = chSb.ToString().Trim();
            if (chars.Length > 0 && !chars.EndsWith('.')) chars += ".";
            return (title, NullIfEmpty(chars));
        }

        private static string CleanText(string raw) => GoszakupkiText.Clean(raw);

        private static string? NullIfEmpty(string? s) =>
            string.IsNullOrWhiteSpace(s) ? null : s;

        private static (int? number, string? title) ParseLotHeader(string raw)
        {
            // Текст ссылки лота: "1\nПоставка лекарственного препарата..." или "1 Поставка..."
            // Разделяем по первому пробелу/переводу строки — слева номер, справа название.
            var trimmed = Regex.Replace(raw, @"\s+", " ").Trim();
            if (string.IsNullOrEmpty(trimmed)) return (null, null);
            var firstSpace = trimmed.IndexOf(' ');
            if (firstSpace < 0) return (int.TryParse(trimmed, out var n) ? n : null, null);

            var head = trimmed[..firstSpace];
            var rest = trimmed[(firstSpace + 1)..].Trim();
            return (int.TryParse(head, out var num) ? num : null,
                    string.IsNullOrEmpty(rest) ? null : rest);
        }

        private static string? ExtractLotIdFromHref(string? href)
        {
            if (string.IsNullOrEmpty(href)) return null;
            var m = Regex.Match(href, @"lotId=(\d+)");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static (string? code, string? description) SplitCodeAndDesc(string raw)
        {
            var text = Regex.Replace(HtmlEntity.DeEntitize(raw), @"\s+", " ").Trim();
            if (string.IsNullOrEmpty(text)) return (null, null);

            var codeMatches = Regex.Matches(text, @"\b\d{2}\.\d{2}(?:\.\d+)*\b");
            if (codeMatches.Count > 0)
            {
                var firstCode = codeMatches[0].Value;
                var descriptions = new List<string>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (var i = 0; i < codeMatches.Count && descriptions.Count < 8; i++)
                {
                    var match = codeMatches[i];
                    var currentCode = match.Value;
                    var start = match.Index + match.Length;
                    var end = i + 1 < codeMatches.Count ? codeMatches[i + 1].Index : text.Length;
                    var currentDescription = text[start..end].Trim(' ', ',', ';', '.', ':');
                    if (string.IsNullOrEmpty(currentDescription)) continue;

                    var value = currentCode == firstCode
                        ? currentDescription
                        : $"{currentCode} {currentDescription}";
                    var key = Regex.Replace(value.ToLowerInvariant(), @"\s+", " ");
                    if (!seen.Add(key)) continue;
                    descriptions.Add(value);
                }

                var compactDesc = string.Join("; ", descriptions);
                if (compactDesc.Length > 700)
                    compactDesc = compactDesc[..700].Trim() + "…";

                return (firstCode, string.IsNullOrEmpty(compactDesc) ? null : compactDesc);
            }

            var firstSpace = text.IndexOf(' ');
            if (firstSpace < 0) return (text, null);
            var code = text[..firstSpace];
            var desc = text[(firstSpace + 1)..].Trim();
            if (desc.Length > 700)
                desc = desc[..700].Trim() + "…";
            return (code, string.IsNullOrEmpty(desc) ? null : desc);
        }

        private static DateTime? ExtractUpdatedAtFromDoc(HtmlDocument doc)
        {
            // Универсальный селектор: ищем узел с текстом "Обновлено", совместимый с обоими шаблонами:
            //   223-ФЗ: div.data-block__title  / div.data-block__value
            //   44-ФЗ:  span.cardMainInfo__title / span.cardMainInfo__content
            var titleNode = doc.DocumentNode.SelectSingleNode(
                "//*[(contains(@class,'data-block__title') or contains(@class,'cardMainInfo__title')) "
                + "and normalize-space(text())='Обновлено']");
            if (titleNode?.ParentNode == null) return null;

            var valueNode = titleNode.ParentNode.SelectSingleNode(
                ".//*[contains(@class,'data-block__value') or contains(@class,'cardMainInfo__content')]");
            if (valueNode == null) return null;

            var raw = HtmlEntity.DeEntitize(valueNode.InnerText).Trim();
            return ParseDate(raw);
        }

        private static DateTime? ParseDate(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            var cleaned = Regex.Replace(raw, @"\s*\(.*?\)\s*", "").Trim();

            string[] formats = {
        "dd.MM.yyyy HH:mm",
        "dd.MM.yyyy",
        "dd.MM.yyyy HH:mm:ss"
    };

            if (DateTime.TryParseExact(cleaned, formats,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
                return DateTime.SpecifyKind(result, DateTimeKind.Utc);

            return null;
        }

        private static Dictionary<string, string> ExtractSections44(HtmlDocument doc)
        {
            var result = new Dictionary<string, string>();
            var sections = doc.DocumentNode
                .SelectNodes("//section[contains(@class, 'blockInfo__section')]");

            if (sections == null) return result;

            foreach (var section in sections)
            {
                var title = section
                    .SelectSingleNode(".//span[contains(@class,'section__title')]")
                    ?.InnerText;
                var info = section
                    .SelectSingleNode(".//span[contains(@class,'section__info')]")
                    ?.InnerText;

                title = CleanText(title ?? string.Empty);
                info = CleanText(info ?? string.Empty);

                if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(info))
                    result[title] = info;
            }

            return result;
        }

        private static Dictionary<string, string> ExtractSections223(HtmlDocument doc)
        {
            var result = new Dictionary<string, string>();
            var titles = doc.DocumentNode.SelectNodes("//div[@class='common-text__title']");
            if (titles == null) return result;

            foreach (var titleNode in titles)
            {
                var title = titleNode.InnerText.Trim();
                var valueNode = titleNode.ParentNode
                    .SelectSingleNode("./div[contains(@class,'common-text__value')]");
                var value = ExtractCommonTextValue223(title, valueNode);
                if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(value))
                    result[title] = value;
            }
            return result;
        }

        private static string? ExtractCommonTextValue223(string title, HtmlNode? valueNode)
        {
            if (valueNode == null) return null;

            if (NormalizeSectionTitle(title).Contains("наименование организации", StringComparison.Ordinal))
            {
                var nameNode = valueNode.SelectSingleNode(".//*[contains(@class,'common-text__value_no-padding')]")
                    ?? valueNode.SelectSingleNode(".//a[contains(@href, '/epz/organization/view')]");
                if (nameNode != null)
                    return CleanText(nameNode.InnerText);
            }

            return CleanText(valueNode.InnerText);
        }


        // ---------------- Извлечение ссылок на документы ----------------

        public List<DocumentLink> ExtractDocumentLinks(string html, string? lawType, string baseUrl = "https://zakupki.gov.ru")
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            return ResolveDocumentsParser(lawType).ExtractDocumentLinks(doc, baseUrl);
        }

        // Конвертирует URL common-info тендера в URL вкладки "Документы".
        // Examples:
        //  .../notice223/view/common-info.html?noticeInfoId=X → .../notice223/view/documents.html?...
        //  .../ea20/view/common-info.html?regNumber=Y         → .../ea20/view/documents.html?...
        //  .../notice223/common-info.html?noticeInfoId=X      → .../notice223/documents.html?...
        // Если segment уже documents.html — не меняется.
        public static string BuildDocumentsUrl(string baseUrl) =>
            Regex.Replace(baseUrl, @"/[\w-]+\.html(?=(\?|$))", "/documents.html");

        internal static List<DocumentLink> ExtractDocumentLinks44(HtmlDocument doc, string baseUrl)
        {
            var result = new List<DocumentLink>();
            // Один XPath с union → ноды в порядке документа, отслеживаем текущую секцию
            var nodes = doc.DocumentNode.SelectNodes(
                "//h2[contains(@class,'blockInfo__title')] | " +
                "//div[contains(@class,'attachment')]//span[@class='section__value']/a[contains(@href,'filestore/public/1.0/download/priz/file.html')]");
            if (nodes == null) return result;

            string? currentSection = null;
            foreach (var node in nodes)
            {
                if (node.Name == "h2")
                {
                    currentSection = HtmlEntity.DeEntitize(node.InnerText).Trim();
                    continue;
                }

                var href = node.GetAttributeValue("href", "");
                if (string.IsNullOrWhiteSpace(href)) continue;

                // title содержит имя файла с расширением
                var fileName = HtmlEntity.DeEntitize(node.GetAttributeValue("title", "")).Trim();
                // innerText — описание (тип документа)
                var description = HtmlEntity.DeEntitize(node.InnerText).Trim();

                if (string.IsNullOrEmpty(fileName))
                    fileName = description;

                result.Add(new DocumentLink
                {
                    Url = AbsoluteUrl(href, baseUrl),
                    FileName = fileName,
                    Description = string.IsNullOrEmpty(description) || description == fileName ? null : description,
                    Section = currentSection,
                    ContentType = GuessContentType(fileName)
                });
            }
            return result;
        }

        internal static List<DocumentLink> ExtractDocumentLinks223(HtmlDocument doc, string baseUrl)
        {
            var result = new List<DocumentLink>();
            var nodes = doc.DocumentNode.SelectNodes(
                "//div[@class='title'] | " +
                "//a[contains(@href,'/download/download.html?id=')]");
            if (nodes == null) return result;

            string? currentSection = null;
            foreach (var node in nodes)
            {
                if (node.Name == "div")
                {
                    currentSection = HtmlEntity.DeEntitize(node.InnerText).Trim();
                    continue;
                }

                var href = node.GetAttributeValue("href", "");
                if (string.IsNullOrWhiteSpace(href)) continue;

                var fileName = HtmlEntity.DeEntitize(node.InnerText).Trim();
                if (string.IsNullOrEmpty(fileName)) continue;

                result.Add(new DocumentLink
                {
                    Url = AbsoluteUrl(href, baseUrl),
                    FileName = fileName,
                    Description = null, // в 223-ФЗ innerText = имя файла
                    Section = currentSection,
                    ContentType = GuessContentType(fileName)
                });
            }
            return result;
        }

        private static string AbsoluteUrl(string href, string baseUrl)
        {
            if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return href;
            if (href.StartsWith("/"))
                return baseUrl.TrimEnd('/') + href;
            return baseUrl.TrimEnd('/') + "/" + href;
        }

        private static string? GuessContentType(string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            return ext switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".odt" => "application/vnd.oasis.opendocument.text",
                ".ods" => "application/vnd.oasis.opendocument.spreadsheet",
                ".rtf" => "application/rtf",
                ".txt" => "text/plain",
                ".zip" => "application/zip",
                ".rar" => "application/vnd.rar",
                ".7z" => "application/x-7z-compressed",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                _ => null
            };
        }

        private static decimal? ParseDecimal(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = HtmlEntity.DeEntitize(raw);
            var cleaned = Regex.Replace(raw, @"[^\d,.]", "");
            cleaned = cleaned.Replace(",", ".");

            if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
                return result;

            return null;
        }
    }
}
