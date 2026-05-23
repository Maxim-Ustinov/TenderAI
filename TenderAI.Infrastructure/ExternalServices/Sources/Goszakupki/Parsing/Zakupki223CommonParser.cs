using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    internal sealed class Zakupki223CommonParser : IZakupkiTemplateParser
    {
        public ZakupkiTemplate Template => ZakupkiTemplate.TwoTwentyThreeCommon;

        public bool CanHandle(Tender tender, HtmlDocument doc)
        {
            return tender.LawType == "223-ФЗ"
                || tender.Url?.Contains("/223/", StringComparison.OrdinalIgnoreCase) == true;
        }

        public void EnrichTender(Tender tender, HtmlDocument doc)
        {
            GoszakupkiParser.EnrichFrom223(tender, doc);
        }

        public List<TenderLot> ExtractLots(Tender tender, HtmlDocument doc)
        {
            return GoszakupkiParser.ExtractLots223(tender, doc);
        }

        public List<DocumentLink> ExtractDocumentLinks(HtmlDocument doc, string baseUrl)
        {
            return GoszakupkiParser.ExtractDocumentLinks223(doc, baseUrl);
        }
    }
}
