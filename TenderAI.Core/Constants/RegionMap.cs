namespace TenderAI.Core.Constants
{
    public static class RegionMap
    {
        public static readonly Dictionary<string, string> NameToCode = new()
        {
            ["Адыгея Респ"] = "01",
            ["Башкортостан Респ"] = "02",
            ["Бурятия Респ"] = "03",
            ["Алтай Респ"] = "04",
            ["Дагестан Респ"] = "05",
            ["Ингушетия Респ"] = "06",
            ["Кабардино-Балкарская Респ"] = "07",
            ["Калмыкия Респ"] = "08",
            ["Карачаево-Черкесская Респ"] = "09",
            ["Карелия Респ"] = "10",
            ["Коми Респ"] = "11",
            ["Марий Эл Респ"] = "12",
            ["Мордовия Респ"] = "13",
            ["Саха (Якутия) Респ"] = "14",
            ["Северная Осетия - Алания Респ"] = "15",
            ["Татарстан Респ"] = "16",
            ["Тыва Респ"] = "17",
            ["Удмуртская Респ"] = "18",
            ["Хакасия Респ"] = "19",
            ["Чеченская Респ"] = "20",
            ["Чувашская Респ"] = "21",
            ["Алтайский край"] = "22",
            ["Краснодарский край"] = "23",
            ["Красноярский край"] = "24",
            ["Приморский край"] = "25",
            ["Ставропольский край"] = "26",
            ["Хабаровский край"] = "27",
            ["Амурская обл"] = "28",
            ["Архангельская обл"] = "29",
            ["Астраханская обл"] = "30",
            ["Белгородская обл"] = "31",
            ["Брянская обл"] = "32",
            ["Владимирская обл"] = "33",
            ["Волгоградская обл"] = "34",
            ["Вологодская обл"] = "35",
            ["Воронежская обл"] = "36",
            ["Ивановская обл"] = "37",
            ["Иркутская обл"] = "38",
            ["Калининградская обл"] = "39",
            ["Калужская обл"] = "40",
            ["Камчатский край"] = "41",
            ["Кемеровская обл"] = "42",
            ["Кировская обл"] = "43",
            ["Костромская обл"] = "44",
            ["Курганская обл"] = "45",
            ["Курская обл"] = "46",
            ["Ленинградская обл"] = "47",
            ["Липецкая обл"] = "48",
            ["Магаданская обл"] = "49",
            ["Московская обл"] = "50",
            ["Мурманская обл"] = "51",
            ["Нижегородская обл"] = "52",
            ["Новгородская обл"] = "53",
            ["Новосибирская обл"] = "54",
            ["Омская обл"] = "55",
            ["Оренбургская обл"] = "56",
            ["Орловская обл"] = "57",
            ["Пензенская обл"] = "58",
            ["Пермский край"] = "59",
            ["Псковская обл"] = "60",
            ["Ростовская обл"] = "61",
            ["Рязанская обл"] = "62",
            ["Самарская обл"] = "63",
            ["Саратовская обл"] = "64",
            ["Сахалинская обл"] = "65",
            ["Свердловская обл"] = "66",
            ["Смоленская обл"] = "67",
            ["Тамбовская обл"] = "68",
            ["Тверская обл"] = "69",
            ["Томская обл"] = "70",
            ["Тульская обл"] = "71",
            ["Тюменская обл"] = "72",
            ["Ульяновская обл"] = "73",
            ["Челябинская обл"] = "74",
            ["Забайкальский край"] = "75",
            ["Ярославская обл"] = "76",
            ["Москва"] = "77",
            ["Санкт-Петербург"] = "78",
            ["Еврейская АО"] = "79",
            ["Ненецкий АО"] = "83",
            ["Ханты-Мансийский АО"] = "86",
            ["Чукотский АО"] = "87",
            ["Ямало-Ненецкий АО"] = "89",
            ["Крым Респ"] = "82",
            ["Севастополь"] = "92"
        };

        public static string? GetCode(string? regionName)
        {
            if (string.IsNullOrEmpty(regionName)) return null;
            return NameToCode.TryGetValue(regionName, out var code) ? code : null;
        }

        // Обратный поиск: код ОКАТО → название региона (ключ NameToCode).
        public static string? GetName(string? code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            foreach (var kv in NameToCode)
                if (kv.Value == code) return kv.Key;
            return null;
        }

        // Разбор региона из произвольного текста: адрес заказчика, место поставки,
        // "Москва МСК (UTC+3)" и т.п. Это важно для 223-ФЗ: на карточке часто нет
        // отдельного поля "Регион", но регион явно присутствует в адресах.
        public static string? ResolveCodeFromText(params string?[] values)
        {
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value)) continue;

                var direct = ResolveCode(value);
                if (direct != null) return direct;

                var norm = Normalize(value);
                if (norm.Length == 0) continue;

                var federalCity = ResolveFederalCityFromText(norm);
                if (federalCity != null) return federalCity;

                foreach (var alias in Aliases.OrderByDescending(a => a.Key.Length))
                {
                    if (ContainsPhrase(norm, alias.Key)) return alias.Value;
                }

                foreach (var kv in NameToCode
                    .Select(kv => new { kv.Value, Norm = Normalize(kv.Key) })
                    .Where(x => x.Norm.Length > 0)
                    .OrderByDescending(x => x.Norm.Length))
                {
                    if (ContainsPhrase(norm, kv.Norm)) return kv.Value;
                }
            }

            return null;
        }

        // Текстовые варианты региона для SQL-фильтра по уже сохранённым тендерам,
        // у которых RegionCode ещё null, но есть адрес/место поставки.
        public static IReadOnlyList<string> GetFilterTerms(IEnumerable<string> codes)
        {
            var terms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var code in codes.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct())
            {
                var name = GetName(code);
                if (name != null) AddRegionTerms(name, terms);

                foreach (var alias in Aliases.Where(a => a.Value == code))
                    terms.Add(alias.Key);
            }

            return terms
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .OrderByDescending(t => t.Length)
                .ToList();
        }

        private static void AddRegionTerms(string name, ISet<string> terms)
        {
            terms.Add(name);

            if (name == "Москва")
            {
                terms.Add("г Москва");
                terms.Add("г. Москва");
                terms.Add("город Москва");
                return;
            }

            if (name == "Санкт-Петербург")
            {
                terms.Add("Санкт Петербург");
                terms.Add("г Санкт-Петербург");
                terms.Add("г. Санкт-Петербург");
                terms.Add("город Санкт-Петербург");
                terms.Add("спб");
                return;
            }

            if (name.EndsWith(" Респ", StringComparison.OrdinalIgnoreCase))
            {
                var core = name[..^5].Trim();
                terms.Add(core);
                terms.Add($"{core} Респ");
                terms.Add($"Респ {core}");
                terms.Add($"Республика {core}");
            }
            else if (name.EndsWith(" обл", StringComparison.OrdinalIgnoreCase))
            {
                var core = name[..^4].Trim();
                terms.Add($"{core} обл");
                terms.Add($"{core} область");
                terms.Add($"обл {core}");
                terms.Add($"область {core}");
            }
            else if (name.EndsWith(" край", StringComparison.OrdinalIgnoreCase))
            {
                var core = name[..^5].Trim();
                terms.Add($"{core} край");
                terms.Add($"край {core}");
            }
            else if (name.EndsWith(" АО", StringComparison.OrdinalIgnoreCase))
            {
                var core = name[..^3].Trim();
                terms.Add($"{core} АО");
                terms.Add($"{core} автономный округ");
                terms.Add($"АО {core}");
                terms.Add($"автономный округ {core}");
            }
        }

        // Толерантный разбор региона: принимает и код ("16"), и название в любой
        // разумной форме ("Татарстан", "Республика Татарстан", "Татарстан Респ",
        // "Ростовская область"). Нужен потому что GPT отдаёт названия — числовые
        // коды ОКАТО он галлюцинирует. Возвращает код или null, если не распознан.
        public static string? ResolveCode(string? region)
        {
            if (string.IsNullOrWhiteSpace(region)) return null;
            region = region.Trim();

            // Уже валидный код ОКАТО.
            if (NameToCode.ContainsValue(region)) return region;
            // Точное совпадение по ключу.
            if (NameToCode.TryGetValue(region, out var exact)) return exact;

            var norm = Normalize(region);
            if (norm.Length == 0) return null;

            // Короткие формы и аббревиатуры (Чечня, Якутия, ХМАО, ...).
            if (Aliases.TryGetValue(norm, out var alias)) return alias;

            // Совпадение по нормализованному «ядру» названия.
            foreach (var kv in NameToCode)
                if (Normalize(kv.Key) == norm) return kv.Value;

            return null;
        }

        // Режет тип-слова (область/респ/край/АО), пунктуацию и регистр —
        // остаётся «ядро» названия для устойчивого сравнения.
        private static string Normalize(string s)
        {
            s = s.ToLowerInvariant();
            foreach (var w in NoiseWords) s = s.Replace(w, " ");
            var chars = s.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray();
            var tokens = new string(chars)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 3);
            return string.Join(' ', tokens);
        }

        private static bool ContainsPhrase(string normalizedText, string normalizedPhrase) =>
            normalizedPhrase.Length > 0
            && $" {normalizedText} ".Contains($" {normalizedPhrase} ", StringComparison.Ordinal);

        // Города федерального значения должны побеждать областные прилагательные
        // из адресов: "Москва, ул. Тверская" не должна распознаваться как
        // Тверская область, а "Санкт-Петербург, Московский пр." — как Москва.
        private static string? ResolveFederalCityFromText(string normalizedText)
        {
            if (ContainsPhrase(normalizedText, "санкт петербург")
                || ContainsPhrase(normalizedText, "спб"))
                return "78";
            if (ContainsPhrase(normalizedText, "москва")) return "77";
            if (ContainsPhrase(normalizedText, "севастополь")) return "92";
            return null;
        }

        // Порядок важен: длинные фразы — раньше вложенных коротких.
        private static readonly string[] NoiseWords =
        {
            "автономный округ", "автономная область", "республика", "респ",
            "область", "обл", "край", "город", " ао"
        };

        // Ключи — в нормализованной форме (после Normalize).
        private static readonly Dictionary<string, string> Aliases = new()
        {
            ["чечня"] = "20", ["якутия"] = "14", ["саха"] = "14",
            ["удмуртия"] = "18", ["чувашия"] = "21", ["башкирия"] = "02",
            ["кабардино балкария"] = "07", ["карачаево черкесия"] = "09",
            ["осетия"] = "15", ["северная осетия"] = "15",
            ["хмао"] = "86", ["югра"] = "86", ["янао"] = "89",
            ["питер"] = "78", ["спб"] = "78"
        };
    }
}
