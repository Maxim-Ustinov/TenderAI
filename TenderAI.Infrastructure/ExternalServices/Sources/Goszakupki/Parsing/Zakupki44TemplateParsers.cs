using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    internal abstract class Zakupki44TemplateParserBase : IZakupkiTemplateParser
    {
        public abstract ZakupkiTemplate Template { get; }

        public bool CanHandle(Tender tender, HtmlDocument doc)
        {
            if (tender.LawType == "223-ФЗ") return false;
            return MatchesTemplate(tender, doc);
        }

        public void EnrichTender(Tender tender, HtmlDocument doc)
        {
            GoszakupkiParser.EnrichFrom44(tender, doc);
        }

        public List<TenderLot> ExtractLots(Tender tender, HtmlDocument doc)
        {
            return [GoszakupkiParser.SynthesizeLot44(tender, doc)];
        }

        public List<DocumentLink> ExtractDocumentLinks(HtmlDocument doc, string baseUrl)
        {
            return GoszakupkiParser.ExtractDocumentLinks44(doc, baseUrl);
        }

        protected abstract bool MatchesTemplate(Tender tender, HtmlDocument doc);

        protected static bool UrlContains(Tender tender, string value)
        {
            return tender.Url?.Contains(value, StringComparison.OrdinalIgnoreCase) == true;
        }
    }

    internal sealed class Zakupki44Ea20Parser : Zakupki44TemplateParserBase
    {
        public override ZakupkiTemplate Template => ZakupkiTemplate.FortyFourEa20;

        protected override bool MatchesTemplate(Tender tender, HtmlDocument doc)
        {
            // ea20 — основной текущий шаблон 44-ФЗ. Он также остаётся fallback
            // для неизвестных 44-ФЗ страниц, пока для них нет отдельного парсера.
            _ = tender;
            _ = doc;
            return true;
        }
    }

    internal sealed class Zakupki44Ok20Parser : Zakupki44TemplateParserBase
    {
        public override ZakupkiTemplate Template => ZakupkiTemplate.FortyFourOk20;

        protected override bool MatchesTemplate(Tender tender, HtmlDocument doc)
        {
            return UrlContains(tender, "/ok20/");
        }
    }

    internal sealed class Zakupki44Zk20Parser : Zakupki44TemplateParserBase
    {
        public override ZakupkiTemplate Template => ZakupkiTemplate.FortyFourZk20;

        protected override bool MatchesTemplate(Tender tender, HtmlDocument doc)
        {
            return UrlContains(tender, "/zk20/");
        }
    }
}
