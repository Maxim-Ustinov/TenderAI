using HtmlAgilityPack;
using TenderAI.Core.DTOs;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices.Sources.Goszakupki
{
    internal interface IZakupkiTemplateParser
    {
        ZakupkiTemplate Template { get; }

        bool CanHandle(Tender tender, HtmlDocument doc);

        void EnrichTender(Tender tender, HtmlDocument doc);

        List<TenderLot> ExtractLots(Tender tender, HtmlDocument doc);

        List<DocumentLink> ExtractDocumentLinks(HtmlDocument doc, string baseUrl);
    }
}
