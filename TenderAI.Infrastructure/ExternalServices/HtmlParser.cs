using HtmlAgilityPack;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class HtmlParser
    {
        public void EnrichTender(Tender tender, string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var sections = ExtractSections(doc);

            tender.Customer ??= new Customer();
            tender.TenderProcedure ??= new TenderProcedure();
            tender.ContractPrice ??= new ContractPrice();

            // TODO: заполнение полей — сделаем позже когда сущности будут финальными
            // Примерно:
            // tender.Customer.Organization = sections.GetValueOrDefault("Организация, осуществляющая размещение");
            // tender.Customer.PostalAddress = sections.GetValueOrDefault("Почтовый адрес");
            // ... и т.д.
        }

        private static Dictionary<string, string> ExtractSections(HtmlDocument doc)
        {
            var result = new Dictionary<string, string>();
            var sections = doc.DocumentNode
                .SelectNodes("//section[contains(@class, 'blockInfo__section')]");

            if (sections == null) return result;

            foreach (var section in sections)
            {
                var title = section
                    .SelectSingleNode(".//span[@class='section__title']")
                    ?.InnerText.Trim();
                var info = section
                    .SelectSingleNode(".//span[@class='section__info']")
                    ?.InnerText.Trim();

                if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(info))
                    result[title] = info;
            }

            return result;
        }
    }
}
