using TenderAI.Core.Entities;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;

var tests = new (string Name, Action Run)[]
{
    ("44-ФЗ common-info: core fields", HtmlParserFixtureTests.EnrichTender44ExtractsCoreFields),
    ("44-ФЗ common-info: variant section labels", HtmlParserFixtureTests.EnrichTender44AcceptsVariantSectionLabels),
    ("44-ФЗ common-info: purchase objects", HtmlParserFixtureTests.ExtractLots44ExtractsPurchaseObjects),
    ("44-ФЗ documents: document links", HtmlParserFixtureTests.ExtractDocumentLinks44ExtractsFiles),
    ("223-ФЗ common-info: core fields", HtmlParserFixtureTests.EnrichTender223ExtractsCoreFields),
    ("223-ФЗ lot-list: lots and compact classifiers", HtmlParserFixtureTests.ExtractLots223CompactsClassifierDescriptions),
    ("223-ФЗ documents: document links", HtmlParserFixtureTests.ExtractDocumentLinks223ExtractsFiles),
    ("parse coverage: tender flags", HtmlParserFixtureTests.ParseCoverageDetectsFilledFields),
    ("44-ФЗ contracts list: parse cards", Contracts44ListFixtureTests.ParseSearchPage_ExtractsCards),
    ("44-ФЗ contracts list: tretyakov fixture", Contracts44ListFixtureTests.ParseSearchPage_Tretyakov),
    ("44-ФЗ contracts list: termination flag", Contracts44ListFixtureTests.IsTerminatedComputedFromStage),
    ("223-ФЗ contracts list: parse cards", Contracts223ListFixtureTests.ParseSearchPage_ExtractsCards),
    ("223-ФЗ contracts list: extracts SourceInternalId", Contracts223ListFixtureTests.ParseSearchPage_ExtractsSourceInternalId),
    ("223-ФЗ contracts list: rzd fixture", Contracts223ListFixtureTests.ParseSearchPage_Rzd),
};

var failures = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"[PASS] {test.Name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"[FAIL] {test.Name}");
        Console.WriteLine($"       {ex.Message}");
    }
}

if (failures > 0)
{
    Console.WriteLine();
    Console.WriteLine($"Parser fixture tests failed: {failures}/{tests.Length}");
    Environment.ExitCode = 1;
    return;
}

Console.WriteLine();
Console.WriteLine($"Parser fixture tests passed: {tests.Length}/{tests.Length}");

internal static class HtmlParserFixtureTests
{
    private static readonly GoszakupkiParser Parser = new();

    public static void EnrichTender44ExtractsCoreFields()
    {
        var tender = NewTender("44-ФЗ");
        var html = ReadFixture("44-ea20-common-info.html");

        Parser.EnrichTender(tender, html);

        Check.Equal("77", tender.RegionCode, "RegionCode");
        Check.Equal("РОССИЙСКИЙ ИНСТИТУТ ТЕАТРАЛЬНОГО ИСКУССТВА - ГИТИС", tender.Customer?.Organization, "Customer.Organization");
        Check.Equal("contracts@gitis.net", tender.Customer?.Email, "Customer.Email");
        Check.Equal("7-495-1376931", tender.Customer?.PhoneNumber, "Customer.PhoneNumber");
        Check.Equal("Петров П. П.", tender.Customer?.ResponsiblePerson, "Customer.ResponsiblePerson");
        Check.Equal("Проведение работ по реставрации объекта культурного наследия", tender.Title, "Title");
        Check.Equal("Открытый конкурс в электронной форме", tender.TenderType, "TenderType");
        Check.Equal(1_646_040_369.80m, tender.ContractPrice?.StartPrice, "ContractPrice.StartPrice");
        Check.Equal("202603731001149001000008", tender.PlanGraphPosition, "PlanGraphPosition");
        Check.Equal("Сбербанк-АСТ", tender.ElectronicPlatform?.Name, "ElectronicPlatform.Name");
        Check.Equal("г Москва, Малый Кисловский пер, д. 6", tender.ContractConditions?.DeliveryPlace, "ContractConditions.DeliveryPlace");
        Check.True(tender.BidAssurance?.Required == true, "BidAssurance.Required");
        Check.Equal(8_230_201.85m, tender.BidAssurance?.Amount, "BidAssurance.Amount");
        Check.True(tender.ExecutionAssurance?.Required == true, "ExecutionAssurance.Required");
        Check.Equal(20m, tender.ExecutionAssurance?.Percent, "ExecutionAssurance.Percent");
        Check.NotNull(tender.TenderProcedure?.ApplicationDeadline, "TenderProcedure.ApplicationDeadline");
        Check.NotNull(tender.UpdatedAt, "UpdatedAt");
        Check.Contains("субъектам малого предпринимательства", tender.ParticipantRequirements?.Requirements?.FirstOrDefault(), "ParticipantRequirements.Requirements");
    }

    public static void ExtractLots44ExtractsPurchaseObjects()
    {
        var tender = NewTender("44-ФЗ");
        tender.Title = "Поставка медицинских изделий";
        tender.ContractPrice = new ContractPrice
        {
            StartPrice = 112_112m,
            Currency = "РОССИЙСКИЙ РУБЛЬ"
        };

        var lots = Parser.ExtractLots(tender, ReadFixture("44-ea20-common-info.html"));

        Check.Equal(1, lots.Count, "Lots.Count");
        var lot = lots[0];
        Check.Equal(2, lot.PurchaseObjects.Count, "PurchaseObjects.Count");
        Check.Equal("32.50.50.190", lot.OkpdCode, "Lot.OkpdCode");
        Check.Equal("32.50.50.190-00002876", lot.PurchaseObjects[0].KtruCode, "PurchaseObject.KtruCode");
        Check.Equal("Штука", lot.PurchaseObjects[0].Unit, "PurchaseObject.Unit");
        Check.Equal(2m, lot.PurchaseObjects[0].Quantity, "PurchaseObject.Quantity");
        Check.Equal(56_056m, lot.PurchaseObjects[0].PricePerUnit, "PurchaseObject.PricePerUnit");
        Check.True(lot.PurchaseObjects[0].HasNationalRegime == true, "PurchaseObject.HasNationalRegime");
        Check.Contains("Бактерицидная эффективность", lot.PurchaseObjects[0].DetailedDescription, "PurchaseObject.DetailedDescription");
    }

    public static void EnrichTender44AcceptsVariantSectionLabels()
    {
        var tender = NewTender("44-ФЗ");

        Parser.EnrichTender(tender, ReadFixture("44-ea20-common-info-variant-labels.html"));

        Check.Equal("77", tender.RegionCode, "RegionCode");
        Check.Equal("ГБУ \"Жилищник района Кузьминки\"", tender.Customer?.Organization, "Customer.Organization");
        Check.Equal("zakupki@example.ru", tender.Customer?.Email, "Customer.Email");
        Check.Equal("7-495-6200000", tender.Customer?.PhoneNumber, "Customer.PhoneNumber");
        Check.Equal("Новиков Д. А.", tender.Customer?.ResponsiblePerson, "Customer.ResponsiblePerson");
        Check.Equal(20_000_000m, tender.ContractPrice?.StartPrice, "ContractPrice.StartPrice");
        Check.Equal("Электронный аукцион", tender.TenderType, "TenderType");
        Check.Equal("Оказание услуг по формированию материально-технического запаса", tender.Title, "Title");
        Check.NotNull(tender.TenderProcedure?.ApplicationStartAt, "TenderProcedure.ApplicationStartAt");
        Check.NotNull(tender.TenderProcedure?.ApplicationDeadline, "TenderProcedure.ApplicationDeadline");
        Check.NotNull(tender.TenderProcedure?.ProposalDate, "TenderProcedure.ProposalDate");
        Check.NotNull(tender.TenderProcedure?.DeterminingSupplierTime, "TenderProcedure.DeterminingSupplierTime");
        Check.Equal("АО «Сбербанк-АСТ»", tender.ElectronicPlatform?.Name, "ElectronicPlatform.Name");
        Check.Equal("https://www.sberbank-ast.ru", tender.ElectronicPlatform?.Url, "ElectronicPlatform.Url");
        Check.Equal("202603732006535001000023", tender.PlanGraphPosition, "PlanGraphPosition");
        Check.Equal("г Москва", tender.ContractConditions?.DeliveryPlace, "ContractConditions.DeliveryPlace");
    }

    public static void ExtractDocumentLinks44ExtractsFiles()
    {
        var links = Parser.ExtractDocumentLinks(ReadFixture("44-ea20-documents.html"), "44-ФЗ");

        Check.Equal(2, links.Count, "DocumentLinks.Count");
        Check.Equal("Документация по закупке", links[0].Section, "DocumentLinks[0].Section");
        Check.Equal("Проект контракта.docx", links[0].FileName, "DocumentLinks[0].FileName");
        Check.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", links[0].ContentType, "DocumentLinks[0].ContentType");
        Check.StartsWith("https://zakupki.gov.ru/", links[0].Url, "DocumentLinks[0].Url");
    }

    public static void EnrichTender223ExtractsCoreFields()
    {
        var tender = NewTender("223-ФЗ");

        Parser.EnrichTender(tender, ReadFixture("223-common-info.html"));

        Check.Equal("77", tender.RegionCode, "RegionCode");
        Check.Equal("ГОСУДАРСТВЕННОЕ АВТОНОМНОЕ УЧРЕЖДЕНИЕ ГОРОДА МОСКВЫ", tender.Customer?.Organization, "Customer.Organization");
        Check.Equal("ivanov@example.ru", tender.Customer?.Email, "Customer.Email");
        Check.Equal("Иванов И. И.", tender.Customer?.ResponsiblePerson, "Customer.ResponsiblePerson");
        Check.Equal("Закупка одежды", tender.Title, "Title");
        Check.Equal("Запрос котировок", tender.TenderType, "TenderType");
        Check.Equal("Работа комиссии", tender.Stage, "Stage");
        Check.Equal(460_301.25m, tender.ContractPrice?.StartPrice, "ContractPrice.StartPrice");
        Check.NotNull(tender.TenderProcedure?.ApplicationDeadline, "TenderProcedure.ApplicationDeadline");
        Check.Equal("г. Москва, ул. Тверская, д. 1", tender.TenderProcedure?.ResultsLocation, "TenderProcedure.ResultsLocation");
    }

    public static void ExtractLots223CompactsClassifierDescriptions()
    {
        var tender = NewTender("223-ФЗ");
        var lots = Parser.ExtractLots(tender, ReadFixture("223-lot-list.html"));

        Check.Equal(1, lots.Count, "Lots.Count");
        var lot = lots[0];
        Check.Equal(1, lot.LotNumber, "LotNumber");
        Check.Equal("987654321", lot.LotExternalId, "LotExternalId");
        Check.Equal("45.20.11.519", lot.OkpdCode, "OkpdCode");
        Check.Contains("Прочие услуги", lot.OkpdDescription, "OkpdDescription");
        Check.True(lot.OkpdDescription!.Length < 700, "OkpdDescription must be capped");
        Check.Equal("45.20", lot.OkvedCode, "OkvedCode");
    }

    public static void ExtractDocumentLinks223ExtractsFiles()
    {
        var links = Parser.ExtractDocumentLinks(ReadFixture("223-documents.html"), "223-ФЗ");

        Check.Equal(2, links.Count, "DocumentLinks.Count");
        Check.Equal("Документация по закупке", links[0].Section, "DocumentLinks[0].Section");
        Check.Equal("Информационная карта.docx", links[0].FileName, "DocumentLinks[0].FileName");
        Check.StartsWith("https://zakupki.gov.ru/", links[0].Url, "DocumentLinks[0].Url");
    }

    public static void ParseCoverageDetectsFilledFields()
    {
        var tender = NewTender("44-ФЗ");
        var html = ReadFixture("44-ea20-common-info.html");

        Parser.EnrichTender(tender, html);
        tender.Lots.AddRange(Parser.ExtractLots(tender, html));

        var documents = Parser.ExtractDocumentLinks(ReadFixture("44-ea20-documents.html"), "44-ФЗ")
            .Select(link => new TenderDocument
            {
                Id = Guid.NewGuid(),
                TenderId = tender.Id,
                FileName = link.FileName,
                OriginalUrl = link.Url,
                ContentType = link.ContentType,
                Section = link.Section,
                Description = link.Description,
                FetchedAt = DateTime.UtcNow
            });
        tender.Documents.AddRange(documents);

        var coverage = ParseCoverage.FromTender(tender);

        Check.True(coverage.RegionFound, "Coverage.RegionFound");
        Check.True(coverage.CustomerFound, "Coverage.CustomerFound");
        Check.True(coverage.DeadlineFound, "Coverage.DeadlineFound");
        Check.True(coverage.ContactsFound, "Coverage.ContactsFound");
        Check.True(coverage.DocumentsFound, "Coverage.DocumentsFound");
        Check.True(coverage.LotsFound, "Coverage.LotsFound");
    }

    private static Tender NewTender(string lawType) => new()
    {
        Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        ExternalId = lawType == "223-ФЗ" ? "32616000001" : "0373100114926000015",
        LawType = lawType,
        Url = lawType == "223-ФЗ"
            ? "https://zakupki.gov.ru/223/purchase/public/purchase/info/common-info.html?regNumber=32616000001"
            : "https://zakupki.gov.ru/epz/order/notice/ea20/view/common-info.html?regNumber=0373100114926000015",
        PublishedAt = DateTime.SpecifyKind(new DateTime(2026, 5, 21), DateTimeKind.Utc)
    };

    private static string ReadFixture(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Fixture not found: {path}", path);
        return File.ReadAllText(path);
    }
}

internal static class Contracts44ListFixtureTests
{
    private const string MosZhilNiiInn = "9710075487";
    private const string TretyakovInn = "7706018988";
    private static readonly Contracts44ListParser Parser = new();

    public static void ParseSearchPage_ExtractsCards()
    {
        var html = ReadFixture("contracts44_moszhilnii_p1.html");
        var url = Contracts44ListParser.BuildSearchUrl(MosZhilNiiInn);

        var result = Parser.ParseSearchPage(html, url, MosZhilNiiInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal(10, result.Item!.Count, "contracts.Count");

        var first = result.Item[0];
        Check.Equal("3244304268426000009", first.RegistryNumber, "first.RegistryNumber");
        Check.Equal(44, first.LawType, "first.LawType");
        Check.Equal(MosZhilNiiInn, first.CustomerInn, "first.CustomerInn");
        Check.Equal("Исполнение", first.Stage, "first.Stage");
        Check.Equal(134_850.00m, first.FinalPrice, "first.FinalPrice");
        Check.NotNull(first.ConcludedAt, "first.ConcludedAt");
        Check.NotNull(first.ExecutionEndAt, "first.ExecutionEndAt");
        Check.True(first.IsTerminated == false, "first.IsTerminated == false");
        Check.StartsWith("https://zakupki.gov.ru/", first.Url!, "first.Url absolute");
    }

    public static void ParseSearchPage_Tretyakov()
    {
        var html = ReadFixture("contracts44_tretyakov_p1.html");
        var url = Contracts44ListParser.BuildSearchUrl(TretyakovInn);

        var result = Parser.ParseSearchPage(html, url, TretyakovInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.True(result.Item!.Count >= 5, "contracts.Count >= 5");
        Check.True(result.Item.All(c => c.LawType == 44), "all LawType == 44");
        Check.True(result.Item.All(c => c.CustomerInn == TretyakovInn), "all CustomerInn match");
        Check.True(result.Item.All(c => !string.IsNullOrWhiteSpace(c.RegistryNumber)),
            "all have RegistryNumber");
    }

    public static void IsTerminatedComputedFromStage()
    {
        var html = ReadFixture("contracts44_moszhilnii_p1.html");
        var url = Contracts44ListParser.BuildSearchUrl(MosZhilNiiInn);

        var result = Parser.ParseSearchPage(html, url, MosZhilNiiInn);

        Check.True(result.Item!.All(c =>
                c.IsTerminated == (c.Stage?.StartsWith("Исполнение прекращено",
                    StringComparison.OrdinalIgnoreCase) ?? false)),
            "IsTerminated matches Stage prefix");
    }

    private static string ReadFixture(string name)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", name));
}

internal static class Contracts223ListFixtureTests
{
    private const string ArcticInn = "8706007098";
    private const string RzdInn = "7708503727";
    private static readonly Contracts223ListParser Parser = new();

    public static void ParseSearchPage_ExtractsCards()
    {
        var html = ReadFixture("contracts223_arctic_p1.html");
        var url = Contracts223ListParser.BuildSearchUrl(ArcticInn);

        var result = Parser.ParseSearchPage(html, url, ArcticInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal(10, result.Item!.Count, "contracts.Count");

        var first = result.Item[0];
        Check.Equal("58621005550260000210000", first.RegistryNumber, "first.RegistryNumber");
        Check.Equal(223, first.LawType, "first.LawType");
        Check.Equal(ArcticInn, first.CustomerInn, "first.CustomerInn");
        Check.Equal("Исполнение", first.Stage, "first.Stage");
        Check.Equal(793_132.14m, first.FinalPrice, "first.FinalPrice");
        Check.NotNull(first.ConcludedAt, "first.ConcludedAt");
    }

    public static void ParseSearchPage_ExtractsSourceInternalId()
    {
        var html = ReadFixture("contracts223_arctic_p1.html");
        var url = Contracts223ListParser.BuildSearchUrl(ArcticInn);

        var result = Parser.ParseSearchPage(html, url, ArcticInn);

        var first = result.Item![0];
        Check.Equal("24283104", first.SourceInternalId, "first.SourceInternalId");
        Check.True(result.Item.All(c => !string.IsNullOrWhiteSpace(c.SourceInternalId)),
            "all 223 cards must have SourceInternalId");
    }

    public static void ParseSearchPage_Rzd()
    {
        var html = ReadFixture("contracts223_rzd_p1.html");
        var url = Contracts223ListParser.BuildSearchUrl(RzdInn);

        var result = Parser.ParseSearchPage(html, url, RzdInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.True(result.Item!.Count >= 5, "contracts.Count >= 5");
        Check.True(result.Item.All(c => c.LawType == 223), "all LawType == 223");
        Check.True(result.Item.All(c => c.CustomerInn == RzdInn), "all CustomerInn match");
        Check.True(result.Item.All(c => !string.IsNullOrWhiteSpace(c.SourceInternalId)),
            "all RZD cards must have SourceInternalId");
    }

    private static string ReadFixture(string name)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", name));
}

internal static class Check
{
    public static void Equal<T>(T expected, T actual, string name)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name}: expected '{expected}', got '{actual}'");
    }

    public static void True(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException($"{name}: expected true");
    }

    public static void NotNull(object? value, string name)
    {
        if (value == null)
            throw new InvalidOperationException($"{name}: expected non-null value");
    }

    public static void Contains(string expectedSubstring, string? actual, string name)
    {
        if (actual == null || !actual.Contains(expectedSubstring, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{name}: expected to contain '{expectedSubstring}', got '{actual}'");
    }

    public static void StartsWith(string expectedPrefix, string? actual, string name)
    {
        if (actual == null || !actual.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{name}: expected to start with '{expectedPrefix}', got '{actual}'");
    }
}
