namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    internal static class ZakupkiTemplateParserCatalog
    {
        public static IReadOnlyList<IZakupkiTemplateParser> Create()
        {
            // Порядок важен: специализированные шаблоны идут перед общим 44-ea20 fallback.
            return
            [
                new Zakupki223CommonParser(),
                new Zakupki44Ok20Parser(),
                new Zakupki44Zk20Parser(),
                new Zakupki44Ea20Parser()
            ];
        }
    }
}
