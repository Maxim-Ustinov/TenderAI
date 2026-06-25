using System.Text.Json;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;
using TenderAI.Core.Services;
using TenderAI.Infrastructure.ExternalServices;
using TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki;
using TenderAI.Infrastructure.Jobs;
using TenderAI.Infrastructure.Services;

var tests = new (string Name, Action Run)[]
{
    ("44-ФЗ common-info: core fields", HtmlParserFixtureTests.EnrichTender44ExtractsCoreFields),
    ("44-ФЗ common-info: variant section labels", HtmlParserFixtureTests.EnrichTender44AcceptsVariantSectionLabels),
    ("44-ФЗ common-info: delivery place dedupe", HtmlParserFixtureTests.EnrichTender44DeduplicatesDeliveryPlace),
    ("44-ФЗ common-info: purchase objects", HtmlParserFixtureTests.ExtractLots44ExtractsPurchaseObjects),
    ("44-ФЗ documents: document links", HtmlParserFixtureTests.ExtractDocumentLinks44ExtractsFiles),
    ("223-ФЗ common-info: core fields", HtmlParserFixtureTests.EnrichTender223ExtractsCoreFields),
    ("223-ФЗ lot-list: lots and compact classifiers", HtmlParserFixtureTests.ExtractLots223CompactsClassifierDescriptions),
    ("223-ФЗ documents: document links", HtmlParserFixtureTests.ExtractDocumentLinks223ExtractsFiles),
    ("customer organization links: agencyId and organizationCode", HtmlParserFixtureTests.ExtractOrganizationLinksSupportsBothUrlShapes),
    ("customer organization info: clean fields from section card", HtmlParserFixtureTests.ParseInfoPageExtractsCleanSectionFields),
    ("customer organization search: empty vs degraded detection", HtmlParserFixtureTests.OrganizationSearchEmptyVsDegraded),
    ("feed sort: ranks only real free-score (not placeholder)", HtmlParserFixtureTests.FeedSortRanksOnlyRealScore),
    ("score presenter: free sees tender-only score with warning state", HtmlParserFixtureTests.PresenterFreeDoneReturnsTenderOnlyWithWarning),
    ("score presenter: pro preliminary falls back to tender-only", HtmlParserFixtureTests.PresenterProPreliminaryReturnsTenderOnly),
    ("score presenter: pro done returns customer-aware", HtmlParserFixtureTests.PresenterProDoneReturnsCustomerAware),
    ("score presenter: pro stale customer-aware falls back to preliminary", HtmlParserFixtureTests.PresenterProStaleCustomerAwareFallsBackToPreliminary),
    ("score presenter: free legacy overall falls back to preliminary", HtmlParserFixtureTests.PresenterFreeLegacyOverallFallsBackToPreliminary),
    ("score presenter: pro legacy done without customer-aware is preliminary", HtmlParserFixtureTests.PresenterProLegacyDoneWithoutCustomerAwareIsPreliminary),
    ("customer organization parser: split combined INN/KPP text", HtmlParserFixtureTests.CustomerOrganizationParserSplitsCombinedInnKpp),
    ("parse coverage: tender flags", HtmlParserFixtureTests.ParseCoverageDetectsFilledFields),
    ("44-ФЗ contracts list: parse cards", Contracts44ListFixtureTests.ParseSearchPage_ExtractsCards),
    ("44-ФЗ contracts list: tretyakov fixture", Contracts44ListFixtureTests.ParseSearchPage_Tretyakov),
    ("44-ФЗ contracts list: termination flag", Contracts44ListFixtureTests.IsTerminatedComputedFromStage),
    ("44-ФЗ contracts list: empty search is success", Contracts44ListFixtureTests.EmptySearch_ReturnsSuccessWithNoContracts),
    ("44-ФЗ contracts list: no-results phrase is success", Contracts44ListFixtureTests.NoResultsPhrase_ReturnsSuccessWithNoContracts),
    ("44-ФЗ contracts list: non-empty total without cards is structural fail", Contracts44ListFixtureTests.NonEmptyTotalWithoutCards_StructuralFailure),
    ("223-ФЗ contracts list: parse cards", Contracts223ListFixtureTests.ParseSearchPage_ExtractsCards),
    ("223-ФЗ contracts list: extracts SourceInternalId", Contracts223ListFixtureTests.ParseSearchPage_ExtractsSourceInternalId),
    ("223-ФЗ contracts list: rzd fixture", Contracts223ListFixtureTests.ParseSearchPage_Rzd),
    ("223-ФЗ contracts list: empty search is success", Contracts223ListFixtureTests.EmptySearch_ReturnsSuccessWithNoContracts),
    ("223-ФЗ contracts list: no-results phrase is success", Contracts223ListFixtureTests.NoResultsPhrase_ReturnsSuccessWithNoContracts),
    ("223-ФЗ contracts list: non-empty total without cards is structural fail", Contracts223ListFixtureTests.NonEmptyTotalWithoutCards_StructuralFailure),
    ("44-ФЗ detail: common-info supplier and tender ref", Contract44DetailFixtureTests.ParseCommonInfo_ExtractsSupplierAndTender),
    ("44-ФЗ detail: payment-info okpd", Contract44DetailFixtureTests.ParsePaymentInfo_ExtractsOkpd),
    ("223-ФЗ detail: contract-info parses safely", Contract223DetailFixtureTests.ParseContractInfo_LenientOnMissingFields),
    ("223-ФЗ detail: contract-subject okpd", Contract223DetailFixtureTests.ParseContractSubject_ExtractsOkpd),
    ("stats calculator: empty list returns zeros", CustomerStatsCalculatorTests.Empty_ReturnsZeros),
    ("stats calculator: single contract full data", CustomerStatsCalculatorTests.Single_FullData),
    ("stats calculator: mix smp + terminated counts", CustomerStatsCalculatorTests.Many_MixSmpAndTerminated),
    ("stats calculator: missing savings excluded from avg", CustomerStatsCalculatorTests.MissingSavings_AvgFromNonNull),
    ("stats calculator: top suppliers ordered by value", CustomerStatsCalculatorTests.TopSuppliers_OrderedByValue),
    ("stats calculator: 44+223 combined into one aggregate", CustomerStatsCalculatorTests.Mix_44_And_223_Combined),
    ("tender feed sort: newest uses createdAt tie-breaker", TenderFeedSortTests.Newest_UsesCreatedAtTieBreaker),
    ("tender feed sort: price asc keeps missing prices last", TenderFeedSortTests.PriceAsc_MissingPricesLast),
    ("tender feed filters: keywords search nested tender data", TenderFeedSortTests.Keywords_SearchNestedTenderData),
    ("tender feed filters: score readiness states", TenderFeedSortTests.ScoreReadiness_FiltersThreeStates),
    ("procurement method classifier: common methods", ProcurementMethodClassifierTests.CommonMethods),
    ("advanced stats calculator: empty contracts returns empty snapshot", CustomerAdvancedStatsCalculatorTests.Empty_ReturnsEmptySnapshot),
    ("advanced stats calculator: completeness and monthly breakdowns", CustomerAdvancedStatsCalculatorTests.CompletenessAndBreakdowns),
    ("advanced stats calculator: savings histogram buckets", CustomerAdvancedStatsCalculatorTests.SavingsHistogram_Buckets),
    ("advanced stats calculator: suppliers and okpd groups", CustomerAdvancedStatsCalculatorTests.SuppliersAndOkpdGroups),
    ("advanced stats calculator: supplier regions", CustomerAdvancedStatsCalculatorTests.SupplierRegions),
    ("customer analytics snapshot: empty defaults serialize", CustomerAnalyticsSnapshotTests.EmptyDefaults_Serialize),
    ("customer analytics snapshot: roundtrip preserves typed payload", CustomerAnalyticsSnapshotTests.RoundTrip_PreservesTypedPayload),
    ("customer analytics dto: advanced snapshot parsed", CustomerAnalyticsSnapshotTests.Dto_ParsesAdvancedSnapshot),
    ("customer analytics prompt: null snapshot is explicit", CustomerAnalyticsPromptBuilderTests.NullSnapshot_IsExplicit),
    ("customer analytics prompt: builds compact summary", CustomerAnalyticsPromptBuilderTests.BuildsCompactSummary),
    ("customer ai summary prompt: includes advanced compact summary", CustomerAiSummaryPromptBuilderTests.IncludesAdvancedCompactSummary),
    ("ai summary trigger: below min contracts skips", CustomerAiSummaryTriggerTests.BelowMinContracts_Skips),
    ("ai summary trigger: missing previous summary generates", CustomerAiSummaryTriggerTests.MissingPreviousSummary_Generates),
    ("ai summary trigger: small delta skips", CustomerAiSummaryTriggerTests.SmallDelta_Skips),
    ("ai summary trigger: completed stats generates", CustomerAiSummaryTriggerTests.CompletedStats_Generates),
    ("ai summary trigger: large delta generates", CustomerAiSummaryTriggerTests.LargeDelta_Generates),
    ("ai summary trigger: savings anomaly generates", CustomerAiSummaryTriggerTests.SavingsAnomaly_Generates),
    ("deep analysis history prompt: includes advanced compact summary", DeepAnalysisCustomerHistoryPromptBuilderTests.IncludesAdvancedCompactSummary),
    ("deep analysis aggregator: customer reliability from stats", DeepAnalysisAggregatorTests.CustomerReliability_UsesStatsScore),
    ("deep analysis aggregator: zero-contract stats are neutral", DeepAnalysisAggregatorTests.ZeroContractsStats_AreNeutral),
    ("deep analysis aggregator: no stats keeps gpt component", DeepAnalysisAggregatorTests.NoStats_KeepsGptComponent),
    ("deep analysis eligibility: expired deadline is inactive", DeepAnalysisEligibilityTests.ExpiredDeadline_IsInactive),
    ("deep analysis eligibility: future deadline is active", DeepAnalysisEligibilityTests.FutureDeadline_IsActive),
    ("deep analysis eligibility: unknown deadline requires application stage", DeepAnalysisEligibilityTests.UnknownDeadline_RequiresApplicationStage),
    ("protocol participants: bid-list extracts counts", ProtocolParticipantsParserTests.BidList_ExtractsCounts),
    ("protocol participants: inconsistent summary warns", ProtocolParticipantsParserTests.BidList_InconsistentSummary_Warns),
    ("protocol participants: missing summary is structural fail", ProtocolParticipantsParserTests.BidList_MissingSummary_IsStructuralFail),
    ("protocol participants: procedure and protocol-id helpers", ProtocolParticipantsParserTests.Helpers_ProcedureAndProtocolId),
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
        Check.Equal("7703011490", tender.Customer?.Inn, "Customer.Inn");
        Check.Equal("770301001", tender.Customer?.Kpp, "Customer.Kpp");
        Check.Equal("1027700180380", tender.Customer?.Ogrn, "Customer.Ogrn");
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

    public static void EnrichTender44DeduplicatesDeliveryPlace()
    {
        var tender = NewTender("44-ФЗ");

        Parser.EnrichTender(tender, """
            <html><body>
                <section class="blockInfo__section section">
                    <span class="section__title">Место поставки товара, выполнения работы или оказания услуги</span>
                    <span class="section__info">
                        г Москва, ул Тверская, д. 1;
                        г Москва, ул Тверская, д. 1;
                        г Москва, ул Тверская, д. 1
                    </span>
                </section>
            </body></html>
            """);

        Check.Equal("г Москва, ул Тверская, д. 1", tender.ContractConditions?.DeliveryPlace, "ContractConditions.DeliveryPlace");

        var gluedTender = NewTender("44-ФЗ");
        Parser.EnrichTender(gluedTender, """
            <html><body>
                <section class="blockInfo__section section">
                    <span class="section__title">Место поставки товара</span>
                    <span class="section__info">
                        г Москва, ул Тверская, д. 1 г Москва, ул Тверская, д. 1
                    </span>
                </section>
            </body></html>
            """);

        Check.Equal("г Москва, ул Тверская, д. 1", gluedTender.ContractConditions?.DeliveryPlace, "ContractConditions.DeliveryPlace glued");

        // Реальный кейс (извещение 0373200017326000269): 19 объектов закупки → адрес
        // повторён через <br>, разделитель повторов — пробел, а в самом адресе есть
        // внутренний «;». Split по «;» бьёт адрес пополам; добивает CollapseRepeatedWholeValue.
        var multiObjectTender = NewTender("44-ФЗ");
        Parser.EnrichTender(multiObjectTender, """
            <html><body>
                <section class="blockInfo__section section">
                    <span class="section__title">Место поставки товара, выполнения работы или оказания услуги</span>
                    <span class="section__info">
                        Российская Федерация, г Москва, Город Москва; Бульвар Маршала Катукова<br>
                        Российская Федерация, г Москва, Город Москва; Бульвар Маршала Катукова<br>
                        Российская Федерация, г Москва, Город Москва; Бульвар Маршала Катукова<br>
                        Российская Федерация, г Москва, Город Москва; Бульвар Маршала Катукова
                    </span>
                </section>
            </body></html>
            """);
        Check.Equal("Российская Федерация, г Москва, Город Москва; Бульвар Маршала Катукова", multiObjectTender.ContractConditions?.DeliveryPlace, "ContractConditions.DeliveryPlace multi-object br");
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
        Check.Equal("7700000001", tender.Customer?.Inn, "Customer.Inn");
        Check.Equal("770001001", tender.Customer?.Kpp, "Customer.Kpp");
        Check.Equal("1027700000001", tender.Customer?.Ogrn, "Customer.Ogrn");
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

    public static void ExtractOrganizationLinksSupportsBothUrlShapes()
    {
        var parser = new CustomerOrganizationParser();
        var links = parser.ExtractOrganizationInfoUrls("""
            <a href="/epz/organization/view/info.html?organizationCode=05073000005">44</a>
            <a href="/epz/organization/view223/info.html?agencyId=7613">223</a>
            """);

        Check.Equal(2, links.Count, "OrganizationLinks.Count");
        Check.True(links.Any(l => l.Contains("organizationCode=05073000005")), "organizationCode link");
        Check.True(links.Any(l => l.Contains("agencyId=7613")), "agencyId link");

        // ЕИС также отдаёт ссылку в onclick=getInformation(...) (223-орг., две ссылки
        // внутри) и в <a href> с параметром organizationId (обычные орг.) — оба шейпа
        // должны ловиться, иначе заказчик уходит в not_found.
        var jsLinks = parser.ExtractOrganizationInfoUrls("""
            <div class="registry-entry" onclick="getInformation(0, '/epz/organization/view223/info.html?agencyId=152321', '/epz/organization/view/info.html?organizationId=1433827')">org</div>
            <a href="/epz/organization/view/info.html?organizationId=620383">обычная</a>
            <a href="/epz/organization/view223/info.html?inn=8621005550&kpp=862101001">223 inn/kpp</a>
            """);

        Check.True(jsLinks.Any(l => l.Contains("agencyId=152321")), "onclick agencyId link");
        Check.True(jsLinks.Any(l => l.Contains("organizationId=1433827")), "onclick organizationId link");
        Check.True(jsLinks.Any(l => l.Contains("organizationId=620383")), "href organizationId link");
        Check.True(jsLinks.Any(l => l.Contains("inn=8621005550")), "href inn link (P2a)");
        Check.True(jsLinks.Any(l => l.Contains("kpp=862101001")), "href inn link keeps kpp (not cut at &)");
    }

    public static void ParseInfoPageExtractsCleanSectionFields()
    {
        var parser = new CustomerOrganizationParser();
        // Карточка ЕИС: section__title → section__info внутри section-блоков, всё
        // в контейнере blockInfo (его InnerText = метка + хвост всех полей — на нём
        // прежняя эвристика тащила простыню в Name/ShortName/Address). Лейбл адреса —
        // 223-вариант «Адрес (место нахождения)».
        var result = parser.ParseInfoPage("""
            <html><body>
              <div class="blockInfo">
                <section class="blockInfo__section section">
                  <span class="section__title">Полное наименование</span>
                  <span class="section__info">ГБУ ЛО ЦЕНТР ПАТРИОТИЧЕСКОГО ВОСПИТАНИЯ</span>
                </section>
                <section class="blockInfo__section section">
                  <span class="section__title">Сокращенное наименование</span>
                  <span class="section__info">ГБУ ЛО ЦПВ</span>
                </section>
                <section class="blockInfo__section section">
                  <span class="section__title">ИНН</span>
                  <span class="section__info">4705108995</span>
                </section>
                <section class="blockInfo__section section">
                  <span class="section__title">КПП</span>
                  <span class="section__info">470501001</span>
                </section>
                <section class="blockInfo__section section">
                  <span class="section__title">ОГРН</span>
                  <span class="section__info">1244700005791</span>
                </section>
                <section class="blockInfo__section section">
                  <span class="section__title">Адрес (место нахождения)</span>
                  <span class="section__info">188304, ЛЕНИНГРАДСКАЯ ОБЛАСТЬ, Г. ГАТЧИНА</span>
                </section>
              </div>
            </body></html>
            """, "https://zakupki.gov.ru/epz/organization/view223/info.html?agencyId=1", "4705108995");

        var p = result.Item!;
        Check.True(result.Success, "ParseInfoPage success");
        Check.Equal("ГБУ ЛО ЦЕНТР ПАТРИОТИЧЕСКОГО ВОСПИТАНИЯ", p.Name, "Name without trailing fields");
        Check.Equal("ГБУ ЛО ЦПВ", p.ShortName, "ShortName without trailing fields");
        Check.Equal("4705108995", p.Inn, "Inn");
        Check.Equal("470501001", p.Kpp, "Kpp");
        Check.Equal("1244700005791", p.Ogrn, "Ogrn");
        Check.Equal("188304, ЛЕНИНГРАДСКАЯ ОБЛАСТЬ, Г. ГАТЧИНА", p.Address, "Address without trailing fields");
    }

    public static void OrganizationSearchEmptyVsDegraded()
    {
        var parser = new CustomerOrganizationParser();

        // search-results__total = 0 → легитимная пустая выдача (→ not_found ок).
        Check.True(
            parser.IsEmptyResults("""<html><body><div class="search-results__total">0 записей</div></body></html>"""),
            "zero results = empty");

        // N > 0 → есть результаты, не пусто.
        Check.True(
            !parser.IsEmptyResults("""<html><body><div class="search-results__total">5 записей</div></body></html>"""),
            "non-zero results = not empty");

        // Ни счётчика, ни маркера пустоты → НЕ считаем пустым: это аномальная
        // страница (деградация), повтор — not_found клеить нельзя.
        Check.True(
            !parser.IsEmptyResults("""<html><body><div class="error">502 Bad Gateway</div></body></html>"""),
            "degraded page = not empty");
    }

    public static void FeedSortRanksOnlyRealScore()
    {
        // skipped/failed/pending несут placeholder Profitability/Competition (старый
        // scoring = 70) — в Профит/Конкуренция-сортировках они НЕ должны опережать
        // реальные free-score (preliminary/done), иначе всплывают наверх с «— БАЛЛ».
        static Tender Make(string? status, int profit, int comp) => new()
        {
            Id = Guid.NewGuid(),
            ExternalId = Guid.NewGuid().ToString(),
            Title = "t",
            PublishedAt = new DateTime(2026, 6, 6, 0, 0, 0, DateTimeKind.Utc),
            CreatedAt = DateTime.UtcNow,
            TenderScore = status == null ? null : new TenderScore
            {
                Id = Guid.NewGuid(),
                DeepStatus = status,
                Profitability = profit,
                Competition = comp,
            },
        };

        var done50 = Make("done", 50, 40);
        var skipped70 = Make("skipped", 70, 10);   // placeholder: выше профит, ниже конкуренция
        var prelim60 = Make("preliminary", 60, 30);
        var noScore = Make(null, 0, 0);
        var list = new[] { skipped70, done50, prelim60, noScore }.AsQueryable();

        var byProfit = TenderService.ApplySort(list, TenderFeedSort.ProfitabilityDesc).ToList();
        Check.True(byProfit.IndexOf(prelim60) < byProfit.IndexOf(done50), "profit: real 60 before real 50");
        Check.True(byProfit.IndexOf(done50) < byProfit.IndexOf(skipped70), "profit: real 50 ABOVE placeholder 70");

        var byComp = TenderService.ApplySort(list, TenderFeedSort.CompetitionAsc).ToList();
        Check.True(byComp.IndexOf(prelim60) < byComp.IndexOf(skipped70), "comp: real ABOVE placeholder");
        Check.True(byComp.IndexOf(done50) < byComp.IndexOf(skipped70), "comp: real ABOVE placeholder 2");
    }

    // §5 two-stage: Free всегда видит только состояние-1 (tender-only) с вечным
    // preliminary — даже когда customer-aware итог уже готов в БД.
    public static void PresenterFreeDoneReturnsTenderOnlyWithWarning()
    {
        var score = new TenderScore
        {
            Id = Guid.NewGuid(),
            TenderOnlyOverallScore = 82,
            CustomerAwareOverallScore = 61,
            OverallScore = 61,
            DeepStatus = "done",
            Summary = "pro summary",
            Risks = "[]",
            Recommendation = "participate",
            Confidence = 90,
            TokensUsed = 1234,
            CustomerContextAppliedAt = DateTime.UtcNow,
        };

        TenderScorePresenter.Apply(score, hasActivePro: false);

        Check.True(score.OverallScore == 82, "free: overall = tenderOnly");
        Check.True(score.CustomerAwareOverallScore == null, "free: customerAware stripped");
        Check.True(score.TenderOnlyOverallScore == 82, "free: tenderOnly kept");
        Check.True(score.DeepStatus == "preliminary", "free: status forced to preliminary");
        Check.True(score.Summary == null && score.Risks == null && score.Recommendation == null,
            "free: deep fields stripped");
        Check.True(score.Confidence == null && score.TokensUsed == null
            && score.CustomerContextAppliedAt == null, "free: meta fields stripped");
    }

    public static void PresenterProPreliminaryReturnsTenderOnly()
    {
        var score = new TenderScore
        {
            Id = Guid.NewGuid(),
            TenderOnlyOverallScore = 82,
            CustomerAwareOverallScore = null,
            OverallScore = 82,
            DeepStatus = "preliminary",
            Summary = "summary",
        };

        TenderScorePresenter.Apply(score, hasActivePro: true);

        Check.True(score.OverallScore == 82, "pro prelim: overall = tenderOnly");
        Check.True(score.DeepStatus == "preliminary", "pro prelim: status preliminary");
        Check.True(score.Summary == "summary", "pro prelim: deep fields kept");
    }

    public static void PresenterProDoneReturnsCustomerAware()
    {
        var score = new TenderScore
        {
            Id = Guid.NewGuid(),
            TenderOnlyOverallScore = 82,
            CustomerAwareOverallScore = 61,
            OverallScore = 61,
            DeepStatus = "done",
            Summary = "summary",
            CustomerContextAppliedAt = DateTime.UtcNow,
        };

        TenderScorePresenter.Apply(score, hasActivePro: true);

        Check.True(score.OverallScore == 61, "pro done: overall = customerAware");
        Check.True(score.TenderOnlyOverallScore == 82, "pro done: tenderOnly intact");
        Check.True(score.CustomerAwareOverallScore == 61, "pro done: customerAware intact");
        Check.True(score.DeepStatus == "done", "pro done: status done");
        Check.True(score.Summary == "summary", "pro done: deep fields kept");
    }

    public static void PresenterProStaleCustomerAwareFallsBackToPreliminary()
    {
        var score = new TenderScore
        {
            Id = Guid.NewGuid(),
            TenderOnlyOverallScore = 82,
            CustomerAwareOverallScore = 61,
            OverallScore = 61,
            DeepStatus = "done",
            Summary = "summary",
            CustomerContextAppliedAt = null,
        };

        TenderScorePresenter.Apply(score, hasActivePro: true);

        Check.True(score.OverallScore == 82, "pro stale: overall = tenderOnly");
        Check.True(score.DeepStatus == "preliminary", "pro stale: status preliminary");
        Check.True(score.CustomerAwareOverallScore == null, "pro stale: customerAware stripped");
        Check.True(score.Summary == "summary", "pro stale: deep fields kept");
    }

    public static void PresenterFreeLegacyOverallFallsBackToPreliminary()
    {
        var score = new TenderScore
        {
            Id = Guid.NewGuid(),
            OverallScore = 74,
            DeepStatus = "done",
            Summary = "legacy summary",
        };

        TenderScorePresenter.Apply(score, hasActivePro: false);

        Check.True(score.OverallScore == 74, "free legacy: overall kept");
        Check.True(score.DeepStatus == "preliminary", "free legacy: status preliminary");
        Check.True(score.CustomerAwareOverallScore == null, "free legacy: customer-aware stripped");
        Check.True(score.Summary == null, "free legacy: deep fields stripped");
    }

    public static void PresenterProLegacyDoneWithoutCustomerAwareIsPreliminary()
    {
        var score = new TenderScore
        {
            Id = Guid.NewGuid(),
            OverallScore = 74,
            DeepStatus = "done",
            Summary = "legacy summary",
        };

        TenderScorePresenter.Apply(score, hasActivePro: true);

        Check.True(score.OverallScore == 74, "pro legacy: overall kept");
        Check.True(score.DeepStatus == "preliminary", "pro legacy: status preliminary");
        Check.True(score.CustomerAwareOverallScore == null, "pro legacy: no customer-aware");
        Check.True(score.Summary == "legacy summary", "pro legacy: deep fields kept");
    }

    public static void CustomerOrganizationParserSplitsCombinedInnKpp()
    {
        var parser = new CustomerOrganizationParser();
        var result = parser.ParseInfoPage("""
            <html><body>
                <section>
                    <span>Полное наименование</span>
                    <span>ТЕСТОВЫЙ ЗАКАЗЧИК</span>
                </section>
                <section>
                    <span>ИНН</span>
                    <span>3122008570 КПП 312201001 ОГРН 1023100000000</span>
                </section>
            </body></html>
            """,
            "https://zakupki.gov.ru/epz/organization/view/info.html?organizationCode=000",
            expectedInn: null);

        Check.Equal("3122008570", result.Item?.Inn, "CustomerProfile.Inn");
        Check.Equal("312201001", result.Item?.Kpp, "CustomerProfile.Kpp");
        Check.Equal("1023100000000", result.Item?.Ogrn, "CustomerProfile.Ogrn");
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

    public static void EmptySearch_ReturnsSuccessWithNoContracts()
    {
        const string html = """
            <html><body>
              <div class="search-results__total">0 записей</div>
            </body></html>
            """;

        var result = Parser.ParseSearchPage(
            html,
            Contracts44ListParser.BuildSearchUrl(MosZhilNiiInn),
            MosZhilNiiInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal(0, result.Item!.Count, "contracts.Count");
    }

    public static void NoResultsPhrase_ReturnsSuccessWithNoContracts()
    {
        // Карточек нет, total-блока нет, но есть фраза «не найдены» — это
        // легитимная пустая выдача, а не structural-сломанный DOM.
        const string html = """
            <html><body>
              <p>По заданным параметрам результаты не найдены</p>
            </body></html>
            """;

        var result = Parser.ParseSearchPage(
            html,
            Contracts44ListParser.BuildSearchUrl(MosZhilNiiInn),
            MosZhilNiiInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal(0, result.Item!.Count, "contracts.Count");
    }

    public static void NonEmptyTotalWithoutCards_StructuralFailure()
    {
        // Регрессионный страж: total говорит, что записи есть, а карточек
        // нет — это сломанный DOM, и empty-детектор НЕ должен глотать это
        // молча.
        const string html = """
            <html><body>
              <div class="search-results__total">10 записей</div>
            </body></html>
            """;

        var result = Parser.ParseSearchPage(
            html,
            Contracts44ListParser.BuildSearchUrl(MosZhilNiiInn),
            MosZhilNiiInn);

        Check.True(!result.Success, "result.Success == false");
        Check.Equal(ParseFailureCategory.Structural, result.FailureCategory, "FailureCategory");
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

    public static void EmptySearch_ReturnsSuccessWithNoContracts()
    {
        const string html = """
            <html><body>
              <div class="search-results__total">0 записей</div>
            </body></html>
            """;

        var result = Parser.ParseSearchPage(
            html,
            Contracts223ListParser.BuildSearchUrl(ArcticInn),
            ArcticInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal(0, result.Item!.Count, "contracts.Count");
    }

    public static void NoResultsPhrase_ReturnsSuccessWithNoContracts()
    {
        const string html = """
            <html><body>
              <p>По заданным параметрам результаты не найдены</p>
            </body></html>
            """;

        var result = Parser.ParseSearchPage(
            html,
            Contracts223ListParser.BuildSearchUrl(ArcticInn),
            ArcticInn);

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal(0, result.Item!.Count, "contracts.Count");
    }

    public static void NonEmptyTotalWithoutCards_StructuralFailure()
    {
        const string html = """
            <html><body>
              <div class="search-results__total">1 234 записей</div>
            </body></html>
            """;

        var result = Parser.ParseSearchPage(
            html,
            Contracts223ListParser.BuildSearchUrl(ArcticInn),
            ArcticInn);

        Check.True(!result.Success, "result.Success == false");
        Check.Equal(ParseFailureCategory.Structural, result.FailureCategory, "FailureCategory");
    }

    private static string ReadFixture(string name)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", name));
}

internal static class Contract44DetailFixtureTests
{
    private static readonly Contract44DetailParser Parser = new();

    public static void ParseCommonInfo_ExtractsSupplierAndTender()
    {
        var html = ReadFixture("contract44_detail_moszhilnii.html");
        var result = Parser.ParseCommonInfo(html, "test://44/common");

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal("246524797561", result.Item!.SupplierInn, "SupplierInn");
        Check.Contains("ГАЛУЦКАЯ", result.Item.SupplierName, "SupplierName");
        Check.Equal("0119300000125000457", result.Item.TenderRegNumber, "TenderRegNumber");
        Check.Equal("Электронный аукцион", result.Item.ProcurementMethod, "ProcurementMethod");
        Check.NotNull(result.Item.ExecutionEndAt, "ExecutionEndAt");
    }

    public static void ParsePaymentInfo_ExtractsOkpd()
    {
        var html = ReadFixture("contract44_payment_moszhilnii.html");
        var result = Parser.ParsePaymentInfo(html, "test://44/payment");

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal("10.32.21.000", result.Item!.OkpdCode, "OkpdCode");
        Check.True(!string.IsNullOrWhiteSpace(result.Item.OkpdName), "OkpdName non-empty");
    }

    private static string ReadFixture(string name)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", name));
}

internal static class Contract223DetailFixtureTests
{
    private static readonly Contract223DetailParser Parser = new();

    public static void ParseContractInfo_LenientOnMissingFields()
    {
        // 223-ФЗ часто не публикует SupplierInn / TenderRegNumber — парсер
        // должен возвращать Success=true, ProcurementMethod должен быть найден.
        var html = ReadFixture("contract223_detail_arctic.html");
        var result = Parser.ParseContractInfo(html, "test://223/contract-info");

        Check.True(result.Success, "result.Success (223 lenient)");
        Check.NotNull(result.Item, "result.Item");
        Check.True(!string.IsNullOrWhiteSpace(result.Item!.ProcurementMethod),
            "ProcurementMethod non-empty");
        // TenderRegNumber и SupplierInn могут быть null — это норма для 223.
    }

    public static void ParseContractSubject_ExtractsOkpd()
    {
        var html = ReadFixture("contract223_subject_arctic.html");
        var result = Parser.ParseContractSubject(html, "test://223/contract-subject");

        Check.True(result.Success, "result.Success");
        Check.NotNull(result.Item, "result.Item");
        Check.Equal("35.30.21.000", result.Item!.OkpdCode, "OkpdCode");
        Check.True(!string.IsNullOrWhiteSpace(result.Item.OkpdName), "OkpdName non-empty");
    }

    private static string ReadFixture(string name)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "contracts", name));
}

internal static class CustomerStatsCalculatorTests
{
    private static readonly Guid ProfileId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTime Now =
        DateTime.SpecifyKind(new DateTime(2026, 5, 24, 12, 0, 0), DateTimeKind.Utc);

    public static void Empty_ReturnsZeros()
    {
        var stats = CustomerStatsCalculator.Calculate(ProfileId, [], Now);

        Check.Equal(0, stats.TotalContracts, "TotalContracts");
        Check.Equal(0m, stats.TotalContractsValue, "TotalContractsValue");
        Check.Equal(0, stats.UniqueSuppliersCount, "UniqueSuppliersCount");
        Check.True(stats.AvgSavingsPercent == null, "AvgSavingsPercent is null");
        Check.True(stats.TopSuppliersJson == null, "TopSuppliersJson is null");
        Check.True(stats.TopOkpdJson == null, "TopOkpdJson is null");
    }

    public static void Single_FullData()
    {
        var contracts = new List<Contract>
        {
            new()
            {
                Id = Guid.NewGuid(),
                RegistryNumber = "1",
                LawType = 44,
                CustomerInn = "9710075487",
                SupplierInn = "246524797561",
                SupplierName = "ИП Галуцкая",
                InitialPrice = 150_000m,
                FinalPrice = 134_850m,
                SavingsPercent = 10.10m,
                OkpdCode = "10.32.21.000",
                OkpdName = "Нектары",
                Stage = "Исполнение",
                ConcludedAt = Now.AddMonths(-2),
                IsSmp = true,
                IsTerminated = false
            }
        };

        var stats = CustomerStatsCalculator.Calculate(ProfileId, contracts, Now);

        Check.Equal(1, stats.TotalContracts, "TotalContracts");
        Check.Equal(134_850m, stats.TotalContractsValue, "TotalContractsValue");
        Check.Equal(1, stats.ContractsLast12Months, "ContractsLast12Months");
        Check.Equal(10.10m, stats.AvgSavingsPercent, "AvgSavingsPercent");
        Check.Equal(1, stats.UniqueSuppliersCount, "UniqueSuppliersCount");
        Check.Equal(1, stats.SmpContractsCount, "SmpContractsCount");
        Check.Equal(100m, stats.SmpContractsPercent, "SmpContractsPercent");
        Check.Equal(0, stats.TerminatedContractsCount, "TerminatedContractsCount");
        Check.Equal(134_850m, stats.AvgContractValue, "AvgContractValue");
        Check.True(!string.IsNullOrEmpty(stats.TopSuppliersJson), "TopSuppliersJson not empty");
        Check.True(!string.IsNullOrEmpty(stats.TopOkpdJson), "TopOkpdJson not empty");
    }

    public static void Many_MixSmpAndTerminated()
    {
        // 100 контрактов: 30 СМП, 5 расторгнутых
        var list = new List<Contract>();
        for (var i = 0; i < 100; i++)
        {
            list.Add(new Contract
            {
                Id = Guid.NewGuid(),
                RegistryNumber = $"R{i}",
                LawType = 44,
                CustomerInn = "1234567890",
                SupplierInn = $"S{i % 10}",  // 10 уникальных поставщиков
                FinalPrice = 1000m,
                IsSmp = i < 30,
                IsTerminated = i >= 95,
                Stage = i >= 95 ? "Исполнение прекращено" : "Исполнение"
            });
        }

        var stats = CustomerStatsCalculator.Calculate(ProfileId, list, Now);

        Check.Equal(100, stats.TotalContracts, "TotalContracts");
        Check.Equal(30, stats.SmpContractsCount, "SmpContractsCount");
        Check.Equal(30m, stats.SmpContractsPercent, "SmpContractsPercent");
        Check.Equal(5, stats.TerminatedContractsCount, "TerminatedContractsCount");
        Check.Equal(5m, stats.TerminatedContractsPercent, "TerminatedContractsPercent");
        Check.Equal(10, stats.UniqueSuppliersCount, "UniqueSuppliersCount");
    }

    public static void MissingSavings_AvgFromNonNull()
    {
        // 40 контрактов без SavingsPercent + 10 с известным = AvgSavingsPercent
        // должен считаться только по 10.
        var list = new List<Contract>();
        for (var i = 0; i < 40; i++)
            list.Add(new Contract
            {
                Id = Guid.NewGuid(), RegistryNumber = $"N{i}",
                LawType = 223, CustomerInn = "1",
                SavingsPercent = null
            });
        for (var i = 0; i < 10; i++)
            list.Add(new Contract
            {
                Id = Guid.NewGuid(), RegistryNumber = $"S{i}",
                LawType = 44, CustomerInn = "1",
                SavingsPercent = 20m  // среднее очевидно = 20
            });

        var stats = CustomerStatsCalculator.Calculate(ProfileId, list, Now);
        Check.Equal(50, stats.TotalContracts, "TotalContracts");
        Check.Equal(20m, stats.AvgSavingsPercent, "AvgSavingsPercent uses only non-null");
    }

    public static void TopSuppliers_OrderedByValue()
    {
        var list = new List<Contract>
        {
            // Поставщик A: 1 контракт на 1 млн
            new() { Id = Guid.NewGuid(), RegistryNumber = "A1", LawType = 44,
                    CustomerInn = "1", SupplierInn = "AAA", SupplierName = "ООО А",
                    FinalPrice = 1_000_000m },
            // Поставщик B: 3 контракта на 300к каждый = 900к
            new() { Id = Guid.NewGuid(), RegistryNumber = "B1", LawType = 44,
                    CustomerInn = "1", SupplierInn = "BBB", SupplierName = "ООО Б",
                    FinalPrice = 300_000m },
            new() { Id = Guid.NewGuid(), RegistryNumber = "B2", LawType = 44,
                    CustomerInn = "1", SupplierInn = "BBB", SupplierName = "ООО Б",
                    FinalPrice = 300_000m },
            new() { Id = Guid.NewGuid(), RegistryNumber = "B3", LawType = 44,
                    CustomerInn = "1", SupplierInn = "BBB", SupplierName = "ООО Б",
                    FinalPrice = 300_000m },
            // Поставщик C: 1 контракт на 500к
            new() { Id = Guid.NewGuid(), RegistryNumber = "C1", LawType = 44,
                    CustomerInn = "1", SupplierInn = "CCC", SupplierName = "ООО В",
                    FinalPrice = 500_000m },
        };

        var stats = CustomerStatsCalculator.Calculate(ProfileId, list, Now);
        Check.NotNull(stats.TopSuppliersJson, "TopSuppliersJson");

        using var doc = JsonDocument.Parse(stats.TopSuppliersJson!);
        var arr = doc.RootElement.EnumerateArray().ToList();
        Check.Equal(3, arr.Count, "top suppliers count");
        // Порядок по убыванию суммы: A=1M, B=900k, C=500k
        Check.Equal("AAA", arr[0].GetProperty("inn").GetString(), "first by value");
        Check.Equal("BBB", arr[1].GetProperty("inn").GetString(), "second by value");
        Check.Equal("CCC", arr[2].GetProperty("inn").GetString(), "third by value");
    }

    public static void Mix_44_And_223_Combined()
    {
        var list = new List<Contract>
        {
            new() { Id = Guid.NewGuid(), RegistryNumber = "44-1", LawType = 44,
                    CustomerInn = "1", FinalPrice = 100m,
                    SupplierInn = "S1", SavingsPercent = 10m },
            new() { Id = Guid.NewGuid(), RegistryNumber = "223-1", LawType = 223,
                    CustomerInn = "1", FinalPrice = 200m,
                    SupplierInn = "S2", SavingsPercent = null },  // 223 без поставщика бывает
            new() { Id = Guid.NewGuid(), RegistryNumber = "223-2", LawType = 223,
                    CustomerInn = "1", FinalPrice = 300m,
                    SavingsPercent = null },  // вообще без поставщика
        };

        var stats = CustomerStatsCalculator.Calculate(ProfileId, list, Now);
        Check.Equal(3, stats.TotalContracts, "TotalContracts combined");
        Check.Equal(600m, stats.TotalContractsValue, "TotalContractsValue combined");
        Check.Equal(2, stats.UniqueSuppliersCount, "Unique suppliers (без null)");
        Check.Equal(10m, stats.AvgSavingsPercent, "Avg savings from only one known");
    }
}

internal static class CustomerAdvancedStatsCalculatorTests
{
    private static readonly DateTime Now =
        DateTime.SpecifyKind(new DateTime(2026, 5, 30, 12, 0, 0), DateTimeKind.Utc);

    public static void Empty_ReturnsEmptySnapshot()
    {
        var snapshot = CustomerAdvancedStatsCalculator.Calculate([], [], Now);

        Check.Equal(CustomerAnalyticsSnapshot.CurrentVersion, snapshot.Version, "Version");
        Check.Equal(Now, snapshot.CalculatedAt, "CalculatedAt");
        Check.Equal(0, snapshot.DataCompleteness.TotalContracts, "TotalContracts");
        Check.Equal(0m, snapshot.DataCompleteness.DetailsParsedPercent, "DetailsParsedPercent");
        Check.True(!snapshot.DataCompleteness.IsComplete, "IsComplete false");
        Check.Equal(0, snapshot.ContractDynamics.Count, "ContractDynamics.Count");
        Check.Equal(0, snapshot.LawBreakdown.Count, "LawBreakdown.Count");
        Check.Equal(0, snapshot.StageBreakdown.Count, "StageBreakdown.Count");
        Check.Equal(0, snapshot.ProcurementMethodBreakdown.Count, "ProcurementMethodBreakdown.Count");
        Check.Equal(0, snapshot.ProcurementTypeBreakdown.Count, "ProcurementTypeBreakdown.Count");
        Check.Equal(0, snapshot.SavingsHistogram.Count, "SavingsHistogram.Count");
        Check.Equal(0, snapshot.Suppliers.Count, "Suppliers.Count");
        Check.Equal(0, snapshot.OkpdGroups.Count, "OkpdGroups.Count");
    }

    public static void CompletenessAndBreakdowns()
    {
        var completedAt = Now.AddMinutes(-1);
        var contracts = new List<Contract>
        {
            Contract("1", 44, 100m, concludedAt: new DateTime(2026, 5, 1),
                stage: "Исполнение", procurementMethod: "Электронный аукцион",
                savings: 0m, supplierInn: "S1", detailsParsed: true),
            Contract("2", 44, 200m, concludedAt: new DateTime(2026, 5, 10),
                stage: "Исполнение", procurementMethod: "  Электронный   аукцион  ",
                savings: 10m, detailsParsed: true),
            Contract("3", 223, 300m, concludedAt: new DateTime(2026, 4, 20),
                stage: "Завершено", procurementMethod: "Иной способ закупки",
                supplierInn: "S2", detailsParsed: true),
            Contract("4", 44, 400m, concludedAt: new DateTime(2026, 4, 25),
                stage: "Завершено",
                procurementMethod: "Закупка у единственного поставщика (подрядчика, исполнителя)",
                supplierInn: "S3", detailsParsed: true)
        };

        var snapshot = CustomerAdvancedStatsCalculator.Calculate(contracts, [], Now, completedAt);

        Check.Equal(4, snapshot.DataCompleteness.TotalContracts, "TotalContracts");
        Check.Equal(4, snapshot.DataCompleteness.DetailsParsedContracts, "DetailsParsedContracts");
        Check.Equal(2, snapshot.DataCompleteness.ContractsWithSavingsPercent, "ContractsWithSavingsPercent");
        Check.Equal(3, snapshot.DataCompleteness.ContractsWithSupplier, "ContractsWithSupplier");
        Check.Equal(100m, snapshot.DataCompleteness.DetailsParsedPercent, "DetailsParsedPercent");
        Check.Equal(50m, snapshot.DataCompleteness.SavingsCoveragePercent, "SavingsCoveragePercent");
        Check.True(snapshot.DataCompleteness.IsComplete, "IsComplete");

        Check.Equal(2, snapshot.ContractDynamics.Count, "ContractDynamics.Count");
        Check.Equal(2026, snapshot.ContractDynamics[0].Year, "ContractDynamics[0].Year");
        Check.Equal(4, snapshot.ContractDynamics[0].Month, "ContractDynamics[0].Month");
        Check.Equal(2, snapshot.ContractDynamics[0].Count, "ContractDynamics[0].Count");
        Check.Equal(700m, snapshot.ContractDynamics[0].TotalValue, "ContractDynamics[0].TotalValue");
        Check.Equal(5, snapshot.ContractDynamics[1].Month, "ContractDynamics[1].Month");
        Check.Equal(2, snapshot.ContractDynamics[1].Count, "ContractDynamics[1].Count");
        Check.Equal(300m, snapshot.ContractDynamics[1].TotalValue, "ContractDynamics[1].TotalValue");

        var law44 = snapshot.LawBreakdown.Single(i => i.Key == "44");
        Check.Equal("44-ФЗ", law44.Label, "LawBreakdown 44 label");
        Check.Equal(3, law44.Count, "LawBreakdown 44 count");
        Check.Equal(700m, law44.TotalValue, "LawBreakdown 44 value");
        Check.Equal(75m, law44.CountPercent, "LawBreakdown 44 count percent");

        var active = snapshot.StageBreakdown.Single(i => i.Key == "Исполнение");
        Check.Equal(2, active.Count, "StageBreakdown active count");
        Check.Equal(300m, active.TotalValue, "StageBreakdown active value");

        Check.Equal(3, snapshot.ProcurementMethodBreakdown.Count, "ProcurementMethodBreakdown.Count");
        var auction = snapshot.ProcurementMethodBreakdown.Single(i => i.Key == "Электронный аукцион");
        Check.Equal(2, auction.Count, "ProcurementMethodBreakdown auction count");
        Check.Equal(300m, auction.TotalValue, "ProcurementMethodBreakdown auction value");

        Check.Equal(3, snapshot.ProcurementTypeBreakdown.Count, "ProcurementTypeBreakdown.Count");
        var competitive = snapshot.ProcurementTypeBreakdown.Single(i => i.Key == "competitive");
        Check.Equal(2, competitive.Count, "ProcurementTypeBreakdown competitive count");
        Check.Equal(300m, competitive.TotalValue, "ProcurementTypeBreakdown competitive value");
        var sole = snapshot.ProcurementTypeBreakdown.Single(i => i.Key == "soleSupplier");
        Check.Equal(1, sole.Count, "ProcurementTypeBreakdown soleSupplier count");
        Check.Equal(400m, sole.TotalValue, "ProcurementTypeBreakdown soleSupplier value");
        var unknown = snapshot.ProcurementTypeBreakdown.Single(i => i.Key == "unknown");
        Check.Equal(1, unknown.Count, "ProcurementTypeBreakdown unknown count");
        Check.Equal(300m, unknown.TotalValue, "ProcurementTypeBreakdown unknown value");
    }

    public static void SavingsHistogram_Buckets()
    {
        var contracts = new List<Contract>
        {
            Contract("neg", 44, 100m, savings: -1m),
            Contract("zero", 44, 100m, savings: 0m),
            Contract("low", 44, 100m, savings: 4m),
            Contract("mid", 44, 100m, savings: 12m),
            Contract("high", 44, 100m, savings: 25m),
            Contract("very-high", 44, 100m, savings: 45m),
            Contract("unknown", 44, 100m, savings: null)
        };

        var snapshot = CustomerAdvancedStatsCalculator.Calculate(contracts, [], Now);

        Check.Equal(6, snapshot.SavingsHistogram.Count, "SavingsHistogram.Count");
        Check.Equal(1, snapshot.SavingsHistogram.Single(b => b.Key == "negative").Count, "negative count");
        Check.Equal(1, snapshot.SavingsHistogram.Single(b => b.Key == "zero").Count, "zero count");
        Check.Equal(1, snapshot.SavingsHistogram.Single(b => b.Key == "0-5").Count, "0-5 count");
        Check.Equal(1, snapshot.SavingsHistogram.Single(b => b.Key == "5-15").Count, "5-15 count");
        Check.Equal(1, snapshot.SavingsHistogram.Single(b => b.Key == "15-30").Count, "15-30 count");
        Check.Equal(1, snapshot.SavingsHistogram.Single(b => b.Key == "30-plus").Count, "30-plus count");
        Check.Equal(16.67m, snapshot.SavingsHistogram[0].Percent, "bucket percent");
    }

    public static void SuppliersAndOkpdGroups()
    {
        var contracts = new List<Contract>
        {
            Contract("1", 44, 100m, supplierInn: "S1", supplierName: "ООО 1",
                okpdCode: "41.20.40.000", okpdName: "Строительство"),
            Contract("2", 44, 50m, supplierInn: "S1", supplierName: "ООО 1",
                okpdCode: "41.20.50.000", okpdName: "Строительство"),
            Contract("3", 44, 120m, supplierInn: "S2", supplierName: "ООО 2",
                okpdCode: "10.32.21.000", okpdName: "Нектары"),
            Contract("4", 44, 30m)
        };

        var snapshot = CustomerAdvancedStatsCalculator.Calculate(contracts, [], Now);

        Check.Equal(2, snapshot.Suppliers.Count, "Suppliers.Count");
        Check.Equal("S1", snapshot.Suppliers[0].Inn, "Suppliers[0].Inn");
        Check.Equal(2, snapshot.Suppliers[0].Count, "Suppliers[0].Count");
        Check.Equal(150m, snapshot.Suppliers[0].TotalValue, "Suppliers[0].TotalValue");
        Check.Equal(50m, snapshot.Suppliers[0].ValueSharePercent, "Suppliers[0].ValueSharePercent");
        Check.Equal("S2", snapshot.Suppliers[1].Inn, "Suppliers[1].Inn");
        Check.Equal(40m, snapshot.Suppliers[1].ValueSharePercent, "Suppliers[1].ValueSharePercent");

        Check.Equal(2, snapshot.OkpdGroups.Count, "OkpdGroups.Count");
        Check.Equal("41.20", snapshot.OkpdGroups[0].Code, "OkpdGroups[0].Code");
        Check.Equal(2, snapshot.OkpdGroups[0].Count, "OkpdGroups[0].Count");
        Check.Equal(150m, snapshot.OkpdGroups[0].TotalValue, "OkpdGroups[0].TotalValue");
        Check.Equal(50m, snapshot.OkpdGroups[0].ValueSharePercent, "OkpdGroups[0].ValueSharePercent");
        Check.Equal("10.32", snapshot.OkpdGroups[1].Code, "OkpdGroups[1].Code");
    }

    public static void SupplierRegions()
    {
        var contracts = new List<Contract>
        {
            Contract("1", 44, 100m, supplierInn: "7712345678"), // Москва (77)
            Contract("2", 44, 50m, supplierInn: "7787654321"),  // Москва (77), другой поставщик
            Contract("3", 44, 30m, supplierInn: "2412345678"),  // Красноярский край (24)
            Contract("4", 44, 20m),                              // без поставщика — игнор
        };

        var snapshot = CustomerAdvancedStatsCalculator.Calculate(contracts, [], Now);

        Check.Equal(2, snapshot.SupplierRegions.Count, "SupplierRegions.Count");
        // Москва первой — больше поставщиков (2 из 3 → 66.67%), сумма 150 из 200 → 75%.
        Check.Equal("77", snapshot.SupplierRegions[0].Code, "regions[0].Code");
        Check.Equal("Москва", snapshot.SupplierRegions[0].Name, "regions[0].Name");
        Check.Equal(2, snapshot.SupplierRegions[0].SupplierCount, "regions[0].SupplierCount");
        Check.Equal(150m, snapshot.SupplierRegions[0].TotalValue, "regions[0].TotalValue");
        Check.Equal(66.67m, snapshot.SupplierRegions[0].SupplierSharePercent, "regions[0].SupplierShare");
        Check.Equal(75m, snapshot.SupplierRegions[0].ValueSharePercent, "regions[0].ValueShare");
        // Красноярский край вторым — 1 поставщик.
        Check.Equal("24", snapshot.SupplierRegions[1].Code, "regions[1].Code");
        Check.Equal("Красноярский край", snapshot.SupplierRegions[1].Name, "regions[1].Name");
        Check.Equal(1, snapshot.SupplierRegions[1].SupplierCount, "regions[1].SupplierCount");
    }

    private static Contract Contract(
        string registryNumber,
        int lawType,
        decimal? finalPrice,
        DateTime? concludedAt = null,
        string? stage = null,
        decimal? savings = null,
        string? supplierInn = null,
        string? supplierName = null,
        string? okpdCode = null,
        string? okpdName = null,
        string? procurementMethod = null,
        bool detailsParsed = false)
    {
        return new Contract
        {
            Id = Guid.NewGuid(),
            RegistryNumber = registryNumber,
            LawType = lawType,
            CustomerInn = "9710075487",
            FinalPrice = finalPrice,
            ConcludedAt = concludedAt.HasValue
                ? DateTime.SpecifyKind(concludedAt.Value, DateTimeKind.Utc)
                : null,
            Stage = stage,
            SavingsPercent = savings,
            SupplierInn = supplierInn,
            SupplierName = supplierName,
            OkpdCode = okpdCode,
            OkpdName = okpdName,
            ProcurementMethod = procurementMethod,
            DetailsParsedAt = detailsParsed ? Now : null
        };
    }
}

internal static class ProcurementMethodClassifierTests
{
    public static void CommonMethods()
    {
        Check.Equal(
            ProcurementMethodKind.Competitive,
            ProcurementMethodClassifier.Classify("Электронный аукцион"),
            "auction competitive");
        Check.Equal(
            ProcurementMethodKind.Competitive,
            ProcurementMethodClassifier.Classify("Открытый конкурс в электронной форме"),
            "open competition competitive");
        Check.Equal(
            ProcurementMethodKind.Competitive,
            ProcurementMethodClassifier.Classify("Запрос котировок"),
            "quotation request competitive");
        Check.Equal(
            ProcurementMethodKind.SoleSupplier,
            ProcurementMethodClassifier.Classify("Закупка у единственного поставщика (подрядчика, исполнителя)"),
            "sole supplier");
        Check.Equal(
            ProcurementMethodKind.SoleSupplier,
            ProcurementMethodClassifier.Classify("Закупка, осуществляемая в соответствии с частью 12 статьи 93 Закона № 44-ФЗ"),
            "art.93 part.12 sole supplier");
        Check.Equal(
            ProcurementMethodKind.Unknown,
            ProcurementMethodClassifier.Classify("Иной способ закупки, предусмотренный положением о закупке"),
            "223 other method unknown");
        Check.Equal(
            ProcurementMethodKind.Unknown,
            ProcurementMethodClassifier.Classify("Неконкурентная закупка"),
            "non-competitive generic unknown");
    }
}

internal static class ProtocolParticipantsParserTests
{
    public static void BidList_ExtractsCounts()
    {
        var parser = new ProtocolParticipantsParser();

        var r1 = parser.ParseBidList(
            "<div>Подано заявок 8 (из них соответствует требованиям: 8 ; отклонено: 0)</div>",
            "bid-list-1");
        Check.True(r1.Success, "r1 success");
        Check.Equal<int?>(8, r1.Item!.SubmittedCount, "r1 submitted");
        Check.Equal<int?>(8, r1.Item!.AdmittedCount, "r1 admitted");
        Check.Equal<int?>(0, r1.Item!.RejectedCount, "r1 rejected");
        Check.Equal(0, r1.Issues.Count, "r1 no warnings");

        var r2 = parser.ParseBidList(
            "<div>Подано заявок 3 (из них соответствует требованиям: 2 ; отклонено: 1)</div>",
            "bid-list-2");
        Check.True(r2.Success, "r2 success");
        Check.Equal<int?>(3, r2.Item!.SubmittedCount, "r2 submitted");
        Check.Equal<int?>(2, r2.Item!.AdmittedCount, "r2 admitted");
        Check.Equal<int?>(1, r2.Item!.RejectedCount, "r2 rejected");
    }

    public static void BidList_InconsistentSummary_Warns()
    {
        var parser = new ProtocolParticipantsParser();
        // 5 != 2 + 1 → парсер всё равно Success (подано найдено), но фиксирует Warning.
        var r = parser.ParseBidList(
            "<div>Подано заявок 5 (из них соответствует требованиям: 2 ; отклонено: 1)</div>",
            "bid-list-mismatch");
        Check.True(r.Success, "mismatch still success");
        Check.Equal<int?>(5, r.Item!.SubmittedCount, "mismatch submitted");
        Check.Equal(1, r.Issues.Count, "mismatch warning issued");
    }

    public static void BidList_MissingSummary_IsStructuralFail()
    {
        var parser = new ProtocolParticipantsParser();
        var r = parser.ParseBidList(
            "<div>Результаты определения поставщика</div>", "bid-list-empty");
        Check.True(!r.Success, "missing summary not success");
        Check.Equal(ParseFailureCategory.Structural, r.FailureCategory, "structural category");
        Check.Equal<int?>(null, r.Item!.SubmittedCount, "submitted null");
    }

    public static void Helpers_ProcedureAndProtocolId()
    {
        Check.Equal(
            "ea20",
            ProtocolParticipantsParser.ExtractProcedureCode(
                "https://zakupki.gov.ru/epz/order/notice/ea20/view/common-info.html?regNumber=0346300089326000140"),
            "procedure code");
        Check.Equal(
            "52417883",
            ProtocolParticipantsParser.ExtractFinalProtocolId(
                "<a href=\"/epz/order/notice/ea20/view/protocol/protocol-main-info.html?regNumber=034&protocolId=52417883\">итоги</a>"),
            "final protocol id");
    }
}

internal static class CustomerAnalyticsSnapshotTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static void EmptyDefaults_Serialize()
    {
        var snapshot = new CustomerAnalyticsSnapshot();

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        var restored = JsonSerializer.Deserialize<CustomerAnalyticsSnapshot>(json, JsonOptions);

        Check.NotNull(restored, "Snapshot");
        Check.Equal(CustomerAnalyticsSnapshot.CurrentVersion, restored!.Version, "Version");
        Check.NotNull(restored.DataCompleteness, "DataCompleteness");
        Check.Equal(0, restored!.ContractDynamics.Count, "ContractDynamics.Count");
        Check.Equal(0, restored.LawBreakdown.Count, "LawBreakdown.Count");
        Check.Equal(0, restored.StageBreakdown.Count, "StageBreakdown.Count");
        Check.Equal(0, restored.ProcurementMethodBreakdown.Count, "ProcurementMethodBreakdown.Count");
        Check.Equal(0, restored.ProcurementTypeBreakdown.Count, "ProcurementTypeBreakdown.Count");
        Check.Equal(0, restored.SavingsHistogram.Count, "SavingsHistogram.Count");
        Check.Equal(0, restored.Suppliers.Count, "Suppliers.Count");
        Check.Equal(0, restored.OkpdGroups.Count, "OkpdGroups.Count");
    }

    public static void RoundTrip_PreservesTypedPayload()
    {
        var now = new DateTime(2026, 5, 30, 9, 0, 0, DateTimeKind.Utc);
        var snapshot = new CustomerAnalyticsSnapshot
        {
            CalculatedAt = now,
            DataCompleteness = new CustomerAnalyticsDataCompleteness
            {
                TotalContracts = 10,
                DetailsParsedContracts = 8,
                ContractsWithSavingsPercent = 6,
                ContractsWithSupplier = 7,
                DetailsParsedPercent = 80m,
                SavingsCoveragePercent = 60m,
                SupplierCoveragePercent = 70m,
                IsComplete = false
            },
            ContractDynamics =
            [
                new CustomerMonthlyPoint
                {
                    Year = 2026,
                    Month = 5,
                    Count = 3,
                    TotalValue = 1500m
                }
            ],
            LawBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "44",
                    Label = "44-ФЗ",
                    Count = 7,
                    TotalValue = 1000m,
                    CountPercent = 70m,
                    ValuePercent = 66.67m
                }
            ],
            ProcurementMethodBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "Электронный аукцион",
                    Label = "Электронный аукцион",
                    Count = 6,
                    TotalValue = 800m,
                    CountPercent = 60m,
                    ValuePercent = 53.33m
                }
            ],
            ProcurementTypeBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "competitive",
                    Label = "Конкурентные процедуры",
                    Count = 6,
                    TotalValue = 800m,
                    CountPercent = 60m,
                    ValuePercent = 53.33m
                }
            ],
            SavingsHistogram =
            [
                new CustomerSavingsBucket
                {
                    Key = "zero",
                    Label = "Без снижения",
                    FromPercent = 0m,
                    ToPercent = 0m,
                    Count = 2,
                    Percent = 20m,
                    TotalValue = 300m
                }
            ],
            Suppliers =
            [
                new CustomerSupplierAnalyticsItem
                {
                    Inn = "7703011490",
                    Name = "ООО ТЕСТ",
                    Count = 4,
                    TotalValue = 900m,
                    ValueSharePercent = 60m
                }
            ],
            OkpdGroups =
            [
                new CustomerOkpdAnalyticsItem
                {
                    Code = "41.20",
                    Name = "Строительство",
                    Count = 5,
                    TotalValue = 1200m,
                    ValueSharePercent = 80m
                }
            ]
        };

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        var restored = JsonSerializer.Deserialize<CustomerAnalyticsSnapshot>(json, JsonOptions);

        Check.Equal(CustomerAnalyticsSnapshot.CurrentVersion, restored?.Version, "Version");
        Check.Equal(now, restored!.CalculatedAt, "CalculatedAt");
        Check.Equal(10, restored.DataCompleteness.TotalContracts, "TotalContracts");
        Check.Equal(80m, restored.DataCompleteness.DetailsParsedPercent, "DetailsParsedPercent");
        Check.Equal(2026, restored.ContractDynamics[0].Year, "ContractDynamics[0].Year");
        Check.Equal("44-ФЗ", restored.LawBreakdown[0].Label, "LawBreakdown[0].Label");
        Check.Equal("Электронный аукцион", restored.ProcurementMethodBreakdown[0].Label, "ProcurementMethodBreakdown[0].Label");
        Check.Equal("competitive", restored.ProcurementTypeBreakdown[0].Key, "ProcurementTypeBreakdown[0].Key");
        Check.Equal("zero", restored.SavingsHistogram[0].Key, "SavingsHistogram[0].Key");
        Check.Equal("7703011490", restored.Suppliers[0].Inn, "Suppliers[0].Inn");
        Check.Equal("41.20", restored.OkpdGroups[0].Code, "OkpdGroups[0].Code");
    }

    public static void Dto_ParsesAdvancedSnapshot()
    {
        var now = new DateTime(2026, 5, 30, 10, 0, 0, DateTimeKind.Utc);
        var snapshot = new CustomerAnalyticsSnapshot
        {
            CalculatedAt = now,
            DataCompleteness = new CustomerAnalyticsDataCompleteness
            {
                TotalContracts = 12,
                DetailsParsedContracts = 9,
                DetailsParsedPercent = 75m
            },
            LawBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "44",
                    Label = "44-ФЗ",
                    Count = 12,
                    TotalValue = 1200m,
                    CountPercent = 100m,
                    ValuePercent = 100m
                }
            ]
        };
        var stats = new CustomerProfileStats
        {
            CustomerProfileId = Guid.NewGuid(),
            CalculatedAt = now,
            AdvancedAnalyticsJson = JsonSerializer.Serialize(snapshot, JsonOptions),
            AdvancedAnalyticsVersion = CustomerAnalyticsSnapshot.CurrentVersion,
            AdvancedAnalyticsCalculatedAt = now
        };

        var dto = CustomerProfileStatsDTO.FromEntity(stats);

        Check.NotNull(dto.AdvancedStats, "AdvancedStats");
        Check.Equal(CustomerAnalyticsSnapshot.CurrentVersion, dto.AdvancedStats!.Version, "AdvancedStats.Version");
        Check.Equal(12, dto.AdvancedStats.DataCompleteness.TotalContracts, "AdvancedStats.TotalContracts");
        Check.Equal(1, dto.AdvancedStats.LawBreakdown.Count, "AdvancedStats.LawBreakdown.Count");
        Check.Equal("44-ФЗ", dto.AdvancedStats.LawBreakdown[0].Label, "AdvancedStats.LawBreakdown[0].Label");
    }
}

internal static class CustomerAnalyticsPromptBuilderTests
{
    public static void NullSnapshot_IsExplicit()
    {
        var text = CustomerAnalyticsPromptBuilder.Build(null);

        Check.Contains("пока не собрана", text, "null snapshot message");
    }

    public static void BuildsCompactSummary()
    {
        var snapshot = new CustomerAnalyticsSnapshot
        {
            DataCompleteness = new CustomerAnalyticsDataCompleteness
            {
                TotalContracts = 10,
                DetailsParsedContracts = 8,
                ContractsWithSavingsPercent = 6,
                ContractsWithSupplier = 7,
                DetailsParsedPercent = 80m,
                SavingsCoveragePercent = 60m,
                SupplierCoveragePercent = 70m,
                IsComplete = false
            },
            LawBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "44",
                    Label = "44-ФЗ",
                    Count = 7,
                    TotalValue = 1_200_000m,
                    CountPercent = 70m,
                    ValuePercent = 80m
                }
            ],
            StageBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "Исполнение",
                    Label = "Исполнение",
                    Count = 5,
                    TotalValue = 900_000m,
                    CountPercent = 50m,
                    ValuePercent = 60m
                }
            ],
            ProcurementMethodBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "Электронный аукцион",
                    Label = "Электронный аукцион",
                    Count = 6,
                    TotalValue = 1_100_000m,
                    CountPercent = 60m,
                    ValuePercent = 73.33m
                }
            ],
            ProcurementTypeBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "competitive",
                    Label = "Конкурентные процедуры",
                    Count = 6,
                    TotalValue = 1_100_000m,
                    CountPercent = 60m,
                    ValuePercent = 73.33m
                }
            ],
            SavingsHistogram =
            [
                new CustomerSavingsBucket
                {
                    Key = "zero",
                    Label = "Без снижения",
                    Count = 2,
                    Percent = 33.33m,
                    TotalValue = 300_000m
                }
            ],
            Suppliers =
            [
                new CustomerSupplierAnalyticsItem
                {
                    Inn = "7703011490",
                    Name = "ООО ТЕСТ",
                    Count = 4,
                    TotalValue = 800_000m,
                    ValueSharePercent = 66.67m
                }
            ],
            OkpdGroups =
            [
                new CustomerOkpdAnalyticsItem
                {
                    Code = "41.20",
                    Name = "Строительство",
                    Count = 5,
                    TotalValue = 1_000_000m,
                    ValueSharePercent = 83.33m
                }
            ]
        };

        var text = CustomerAnalyticsPromptBuilder.Build(snapshot);

        Check.Contains("Готовность данных: собирается", text, "completeness status");
        Check.Contains("детали 8/10 (80%)", text, "details coverage");
        Check.Contains("Законы: 44-ФЗ: 7 (70%), 1 200 000 ₽", text, "law breakdown");
        Check.Contains("Способы закупки: Электронный аукцион: 6 (60%), 1 100 000 ₽", text, "procurement method breakdown");
        Check.Contains("Типы процедур: Конкурентные процедуры: 6 (60%), 1 100 000 ₽", text, "procurement type breakdown");
        Check.Contains("Снижение цены: Без снижения: 2 (33.33%), 300 000 ₽", text, "savings bucket");
        Check.Contains("ООО ТЕСТ: 4 контр., 800 000 ₽, доля 66.67%", text, "supplier concentration");
        Check.Contains("41.20 Строительство: 5 контр., 1 000 000 ₽, доля 83.33%", text, "okpd group");
    }
}

internal static class CustomerAiSummaryPromptBuilderTests
{
    public static void IncludesAdvancedCompactSummary()
    {
        var snapshot = new CustomerAnalyticsSnapshot
        {
            DataCompleteness = new CustomerAnalyticsDataCompleteness
            {
                TotalContracts = 12,
                DetailsParsedContracts = 12,
                ContractsWithSavingsPercent = 9,
                ContractsWithSupplier = 10,
                DetailsParsedPercent = 100m,
                SavingsCoveragePercent = 75m,
                SupplierCoveragePercent = 83.33m,
                IsComplete = true
            },
            LawBreakdown =
            [
                new CustomerBreakdownItem
                {
                    Key = "44",
                    Label = "44-ФЗ",
                    Count = 12,
                    TotalValue = 2_500_000m,
                    CountPercent = 100m,
                    ValuePercent = 100m
                }
            ],
            Suppliers =
            [
                new CustomerSupplierAnalyticsItem
                {
                    Inn = "7703011490",
                    Name = "ООО ТЕСТ",
                    Count = 5,
                    TotalValue = 1_500_000m,
                    ValueSharePercent = 60m
                }
            ]
        };
        var profile = new CustomerProfile
        {
            Id = Guid.NewGuid(),
            Inn = "7703011490",
            Name = "Тестовый заказчик"
        };
        var stats = new CustomerProfileStats
        {
            CustomerProfileId = profile.Id,
            TotalContracts = 12,
            TotalContractsValue = 2_500_000m,
            AdvancedAnalyticsJson = JsonSerializer.Serialize(snapshot)
        };

        var payload = CustomerAiSummaryPromptBuilder.BuildPayload(profile, stats, []);
        using var doc = JsonDocument.Parse(payload);
        var statsJson = doc.RootElement.GetProperty("stats");
        var summary = statsJson.GetProperty("analyticsSummary").GetString();

        Check.Contains("Готовность данных: полная", summary ?? "", "analytics summary completeness");
        Check.Contains("ООО ТЕСТ: 5 контр., 1 500 000 ₽, доля 60%", summary ?? "", "analytics summary supplier");
        Check.True(!statsJson.TryGetProperty("topSuppliers", out _), "topSuppliers should be compacted into analyticsSummary");
    }
}

internal static class CustomerAiSummaryTriggerTests
{
    private static readonly Guid ProfileId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    public static void BelowMinContracts_Skips()
    {
        var current = Stats(total: 4, basedOn: 0, summary: null, avgSavings: null);

        var should = CustomerAiSummaryService.ShouldRegenerate(
            current,
            previousStats: null,
            minContracts: 5,
            deltaMinAbsolute: 20,
            deltaPercentageInverse: 20,
            anomalyThreshold: 5m);

        Check.True(!should, "below min contracts should skip");
    }

    public static void MissingPreviousSummary_Generates()
    {
        var current = Stats(total: 5, basedOn: 0, summary: null, avgSavings: null);

        var should = CustomerAiSummaryService.ShouldRegenerate(
            current,
            previousStats: null,
            minContracts: 5,
            deltaMinAbsolute: 20,
            deltaPercentageInverse: 20,
            anomalyThreshold: 5m);

        Check.True(should, "missing previous summary should generate");
    }

    public static void SmallDelta_Skips()
    {
        var previous = Stats(total: 100, basedOn: 100, summary: "готово", avgSavings: 10m);
        var current = Stats(total: 105, basedOn: 0, summary: null, avgSavings: 11m);

        var should = CustomerAiSummaryService.ShouldRegenerate(
            current,
            previous,
            minContracts: 5,
            deltaMinAbsolute: 20,
            deltaPercentageInverse: 20,
            anomalyThreshold: 5m);

        Check.True(!should, "small delta should skip");
    }

    public static void CompletedStats_Generates()
    {
        var previous = Stats(total: 1000, basedOn: 1000, summary: "готово", avgSavings: 10m);
        previous.StatsCompletedAt = null;
        var current = Stats(total: 1000, basedOn: 0, summary: null, avgSavings: 10m);
        current.StatsCompletedAt = DateTime.UtcNow;

        var should = CustomerAiSummaryService.ShouldRegenerate(
            current,
            previous,
            minContracts: 5,
            deltaMinAbsolute: 20,
            deltaPercentageInverse: 20,
            anomalyThreshold: 5m);

        Check.True(should, "completed stats should generate");
    }

    public static void LargeDelta_Generates()
    {
        var previous = Stats(total: 100, basedOn: 100, summary: "готово", avgSavings: 10m);
        var current = Stats(total: 121, basedOn: 0, summary: null, avgSavings: 11m);

        var should = CustomerAiSummaryService.ShouldRegenerate(
            current,
            previous,
            minContracts: 5,
            deltaMinAbsolute: 20,
            deltaPercentageInverse: 20,
            anomalyThreshold: 5m);

        Check.True(should, "large delta should generate");
    }

    public static void SavingsAnomaly_Generates()
    {
        var previous = Stats(total: 100, basedOn: 100, summary: "готово", avgSavings: 10m);
        var current = Stats(total: 101, basedOn: 0, summary: null, avgSavings: 16m);

        var should = CustomerAiSummaryService.ShouldRegenerate(
            current,
            previous,
            minContracts: 5,
            deltaMinAbsolute: 20,
            deltaPercentageInverse: 20,
            anomalyThreshold: 5m);

        Check.True(should, "savings anomaly should generate");
    }

    private static CustomerProfileStats Stats(
        int total,
        int basedOn,
        string? summary,
        decimal? avgSavings)
    {
        return new CustomerProfileStats
        {
            CustomerProfileId = ProfileId,
            TotalContracts = total,
            AvgSavingsPercent = avgSavings,
            AiSummary = summary,
            AiSummaryBasedOnContractCount = basedOn,
            CalculatedAt = DateTime.UtcNow
        };
    }
}

internal static class DeepAnalysisCustomerHistoryPromptBuilderTests
{
    public static void IncludesAdvancedCompactSummary()
    {
        var snapshot = new CustomerAnalyticsSnapshot
        {
            DataCompleteness = new CustomerAnalyticsDataCompleteness
            {
                TotalContracts = 12,
                DetailsParsedContracts = 10,
                ContractsWithSavingsPercent = 8,
                ContractsWithSupplier = 9,
                DetailsParsedPercent = 83.33m,
                SavingsCoveragePercent = 66.67m,
                SupplierCoveragePercent = 75m,
                IsComplete = false
            },
            Suppliers =
            [
                new CustomerSupplierAnalyticsItem
                {
                    Inn = "7703011490",
                    Name = "ООО НОВЫЙ",
                    Count = 5,
                    TotalValue = 1_500_000m,
                    ValueSharePercent = 60m
                }
            ],
            OkpdGroups =
            [
                new CustomerOkpdAnalyticsItem
                {
                    Code = "41.20",
                    Name = "Строительство",
                    Count = 6,
                    TotalValue = 2_000_000m,
                    ValueSharePercent = 80m
                }
            ]
        };
        var stats = new CustomerProfileStats
        {
            TotalContracts = 12,
            TotalContractsValue = 2_500_000m,
            ContractsLast12Months = 9,
            UniqueSuppliersCount = 4,
            AdvancedAnalyticsJson = JsonSerializer.Serialize(snapshot),
            TopSuppliersJson = JsonSerializer.Serialize(new[]
            {
                new { Inn = "0000000000", Name = "ООО СТАРЫЙ", Count = 1, TotalValue = 100m }
            })
        };

        var text = DeepAnalysisCustomerHistoryPromptBuilder.Build(stats);

        Check.Contains("Расширенная статистика v2", text, "advanced section");
        Check.Contains("Готовность данных: собирается", text, "advanced completeness");
        Check.Contains("ООО НОВЫЙ: 5 контр., 1 500 000 ₽, доля 60%", text, "advanced supplier");
        Check.Contains("41.20 Строительство: 6 контр., 2 000 000 ₽, доля 80%", text, "advanced okpd");
        Check.True(!text.Contains("Топ поставщиков:"), "legacy supplier block should not duplicate advanced supplier block");
    }
}

internal static class TenderFeedSortTests
{
    public static void Newest_UsesCreatedAtTieBreaker()
    {
        var published = new DateTime(2026, 06, 06, 0, 0, 0, DateTimeKind.Utc);
        var older = Tender(id: "00000000-0000-0000-0000-000000000001", published, createdAtMinutes: 1);
        var newer = Tender(id: "00000000-0000-0000-0000-000000000002", published, createdAtMinutes: 10);

        var sorted = TenderAI.Core.Services.TenderService
            .ApplySort(new[] { older, newer }.AsQueryable(), TenderFeedSort.Newest)
            .ToList();

        Check.Equal(newer.Id, sorted[0].Id, "newest first");
        Check.Equal(older.Id, sorted[1].Id, "older second");
    }

    public static void PriceAsc_MissingPricesLast()
    {
        var published = new DateTime(2026, 06, 06, 0, 0, 0, DateTimeKind.Utc);
        var expensive = Tender("00000000-0000-0000-0000-000000000001", published, 1, price: 1_000_000m);
        var cheap = Tender("00000000-0000-0000-0000-000000000002", published, 2, price: 100_000m);
        var noPrice = Tender("00000000-0000-0000-0000-000000000003", published, 3);

        var sorted = TenderAI.Core.Services.TenderService
            .ApplySort(new[] { expensive, noPrice, cheap }.AsQueryable(), TenderFeedSort.PriceAsc)
            .ToList();

        Check.Equal(cheap.Id, sorted[0].Id, "cheapest first");
        Check.Equal(expensive.Id, sorted[1].Id, "expensive second");
        Check.Equal(noPrice.Id, sorted[2].Id, "missing price last");
    }

    public static void Keywords_SearchNestedTenderData()
    {
        var published = new DateTime(2026, 06, 06, 0, 0, 0, DateTimeKind.Utc);
        var target = Tender("00000000-0000-0000-0000-000000000001", published, 1);
        target.Title = "Поставка оборудования";
        target.Customer = new Customer
        {
            Organization = "ГБУ Колледж полиции",
            Inn = "7728123456",
            Kpp = "772801001"
        };
        target.Lots.Add(new TenderLot
        {
            Id = Guid.NewGuid(),
            TenderId = target.Id,
            LotNumber = 1,
            OkpdCode = "27.12.22.000",
            DetailedDescription = "Выключатель автоматический"
        });
        target.Documents.Add(new TenderDocument
        {
            Id = Guid.NewGuid(),
            TenderId = target.Id,
            FileName = "Техническое задание.pdf",
            OriginalUrl = "https://example.test/tz.pdf",
            Section = "Документация"
        });

        var other = Tender("00000000-0000-0000-0000-000000000002", published, 2);
        other.Title = "Ремонт кровли";
        other.Customer = new Customer { Inn = "2536000000" };

        var list = new[] { target, other }.AsQueryable();

        var byInn = TenderAI.Core.Services.TenderService
            .ApplyFilters(list, new ParsedSearchParams { Keywords = ["7728123456"] })
            .Select(t => t.Id)
            .ToHashSet();
        Check.True(byInn.SetEquals([target.Id]), "keyword: customer inn");

        var byOkpd = TenderAI.Core.Services.TenderService
            .ApplyFilters(list, new ParsedSearchParams { Keywords = ["27.12.22"] })
            .Select(t => t.Id)
            .ToHashSet();
        Check.True(byOkpd.SetEquals([target.Id]), "keyword: lot okpd");

        var byDocument = TenderAI.Core.Services.TenderService
            .ApplyFilters(list, new ParsedSearchParams { Keywords = ["техническое"] })
            .Select(t => t.Id)
            .ToHashSet();
        Check.True(byDocument.SetEquals([target.Id]), "keyword: document name");
    }

    public static void ScoreReadiness_FiltersThreeStates()
    {
        var published = new DateTime(2026, 06, 06, 0, 0, 0, DateTimeKind.Utc);
        var noneNoScore = Tender("00000000-0000-0000-0000-000000000001", published, 1);
        var noneSkipped = Tender("00000000-0000-0000-0000-000000000002", published, 2);
        noneSkipped.TenderScore = new TenderScore { DeepStatus = "skipped", Profitability = 70, Competition = 70 };
        var preliminary = Tender("00000000-0000-0000-0000-000000000003", published, 3);
        preliminary.TenderScore = new TenderScore
        {
            DeepStatus = "preliminary",
            OverallScore = 62,
            TenderOnlyOverallScore = 62,
            Profitability = 62,
            Competition = 40
        };
        var complete = Tender("00000000-0000-0000-0000-000000000004", published, 4);
        complete.TenderScore = new TenderScore
        {
            DeepStatus = "done",
            OverallScore = 74,
            TenderOnlyOverallScore = 62,
            CustomerAwareOverallScore = 74,
            CustomerContextAppliedAt = DateTime.UtcNow,
            Profitability = 62,
            Competition = 40
        };
        var legacyComplete = Tender("00000000-0000-0000-0000-000000000005", published, 5);
        legacyComplete.TenderScore = new TenderScore
        {
            DeepStatus = "done",
            OverallScore = 80,
            TenderOnlyOverallScore = 80,
            CustomerAwareOverallScore = 91,
            Profitability = 80,
            Competition = 20
        };

        var list = new[] { noneNoScore, noneSkipped, preliminary, complete, legacyComplete }.AsQueryable();

        var none = TenderAI.Core.Services.TenderService
            .ApplyFilters(list, new ParsedSearchParams { ScoreReadiness = ["none"] })
            .Select(t => t.Id)
            .ToHashSet();
        Check.True(none.SetEquals([noneNoScore.Id, noneSkipped.Id]), "none readiness");

        var prelim = TenderAI.Core.Services.TenderService
            .ApplyFilters(list, new ParsedSearchParams { ScoreReadiness = ["preliminary"] })
            .Select(t => t.Id)
            .ToHashSet();
        Check.True(prelim.SetEquals([preliminary.Id, legacyComplete.Id]), "preliminary readiness");

        var full = TenderAI.Core.Services.TenderService
            .ApplyFilters(list, new ParsedSearchParams { ScoreReadiness = ["complete"] })
            .Select(t => t.Id)
            .ToHashSet();
        Check.True(full.SetEquals([complete.Id]), "complete readiness");
    }

    private static Tender Tender(
        string id,
        DateTime publishedAt,
        int createdAtMinutes,
        decimal? price = null)
    {
        return new Tender
        {
            Id = Guid.Parse(id),
            ExternalId = id,
            PublishedAt = publishedAt,
            CreatedAt = publishedAt.AddMinutes(createdAtMinutes),
            ContractPrice = price.HasValue
                ? new ContractPrice { StartPrice = price.Value }
                : null
        };
    }
}

internal static class DeepAnalysisAggregatorTests
{
    public static void CustomerReliability_UsesStatsScore()
    {
        var dto = NewDeepAnalysisDto(customerReliability: 45);
        var stats = new CustomerProfileStats
        {
            CustomerProfileId = Guid.NewGuid(),
            TotalContracts = 120,
            ReliabilityScore = 82,
            UniqueSuppliersCount = 37,
            TerminatedContractsPercent = 1.5m
        };

        DeepAnalysisAggregator.ApplyCustomerStats(dto, stats);
        DeepAnalysisAggregator.FillAggregates(dto);

        var component = dto.Scores!.Profitability!.Components!["customerReliability"];
        Check.Equal(82, component.Score, "customerReliability score");
        Check.Contains("120 контрактов", component.Reasoning, "customerReliability reasoning");
        // 60*0.45 + 82*0.30 + 70*0.25 = 69.1 → 69
        Check.Equal(69, dto.Scores.Profitability.Total, "Profitability total with customer stats");
    }

    public static void NoStats_KeepsGptComponent()
    {
        var dto = NewDeepAnalysisDto(customerReliability: 45);

        DeepAnalysisAggregator.ApplyCustomerStats(dto, stats: null);
        DeepAnalysisAggregator.FillAggregates(dto);

        Check.Equal(45, dto.Scores!.Profitability!.Components!["customerReliability"].Score,
            "customerReliability unchanged");
        // 60*0.45 + 45*0.30 + 70*0.25 = 58
        Check.Equal(58, dto.Scores.Profitability.Total, "Profitability total without customer stats");
    }

    public static void ZeroContractsStats_AreNeutral()
    {
        var dto = NewDeepAnalysisDto(customerReliability: 12);
        var stats = new CustomerProfileStats
        {
            CustomerProfileId = Guid.NewGuid(),
            TotalContracts = 0
        };

        DeepAnalysisAggregator.ApplyCustomerStats(dto, stats);
        DeepAnalysisAggregator.FillAggregates(dto);

        var component = dto.Scores!.Profitability!.Components!["customerReliability"];
        Check.Equal(50, component.Score, "customerReliability neutral score");
        Check.Contains("не негативный сигнал", component.Reasoning, "customerReliability neutral reasoning");
        // 60*0.45 + 50*0.30 + 70*0.25 = 59.5 → 60
        Check.Equal(60, dto.Scores.Profitability.Total, "Profitability total with neutral customer stats");
    }

    private static DeepAnalysisDTO NewDeepAnalysisDto(int customerReliability)
    {
        return new DeepAnalysisDTO
        {
            Confidence = 70,
            Scores = new ScoreBreakdownDTO
            {
                Profitability = new ScoreDetailDTO
                {
                    Components = new Dictionary<string, ComponentScoreDTO>
                    {
                        ["marginPotential"] = new() { Score = 60, Reasoning = "test" },
                        ["customerReliability"] = new() { Score = customerReliability, Reasoning = "gpt" },
                        ["executionSimplicity"] = new() { Score = 70, Reasoning = "test" }
                    }
                },
                Competition = new ScoreDetailDTO
                {
                    Components = new Dictionary<string, ComponentScoreDTO>
                    {
                        ["expectedBidders"] = new() { Score = 50, Reasoning = "test" },
                        ["requirementsStrictness"] = new() { Score = 40, Reasoning = "test" },
                        ["regionalAvailability"] = new() { Score = 60, Reasoning = "test" }
                    }
                }
            }
        };
    }
}

internal static class DeepAnalysisEligibilityTests
{
    private static readonly DateTime Now = new(2026, 6, 10, 12, 0, 0, DateTimeKind.Utc);

    public static void ExpiredDeadline_IsInactive()
    {
        var tender = NewTender("Подача заявок", Now.AddMinutes(-1));

        Check.True(!DeepAnalysisEligibility.IsActiveForDeepAnalysis(tender, Now),
            "expired deadline is inactive");
    }

    public static void FutureDeadline_IsActive()
    {
        var tender = NewTender("Подача заявок", Now.AddHours(1));

        Check.True(DeepAnalysisEligibility.IsActiveForDeepAnalysis(tender, Now),
            "future deadline is active");
    }

    public static void UnknownDeadline_RequiresApplicationStage()
    {
        Check.True(
            DeepAnalysisEligibility.IsActiveForDeepAnalysis(NewTender("ПодачаЗаявок", null), Now),
            "unknown deadline with application stage is active");
        Check.True(
            !DeepAnalysisEligibility.IsActiveForDeepAnalysis(NewTender("Работа комиссии", null), Now),
            "unknown deadline with commission stage is inactive");
        Check.True(
            !DeepAnalysisEligibility.IsActiveForDeepAnalysis(NewTender("Подведение итогов", null), Now),
            "unknown deadline with results stage is inactive");
        Check.True(
            !DeepAnalysisEligibility.IsActiveForDeepAnalysis(NewTender("Закупка завершена", null), Now),
            "unknown deadline with completed stage is inactive");
    }

    private static Tender NewTender(string? stage, DateTime? deadline)
    {
        return new Tender
        {
            Id = Guid.NewGuid(),
            ExternalId = Guid.NewGuid().ToString(),
            Title = "test",
            Stage = stage,
            TenderProcedure = deadline.HasValue
                ? new TenderProcedure { ApplicationDeadline = deadline }
                : null
        };
    }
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
