using HtmlAgilityPack;
using TenderAI.Core.Entities;
using System.Text.RegularExpressions;
using System.Globalization;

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

            tender.Customer.Organization = sections.GetValueOrDefault("Организация, осуществляющая размещение");
            tender.Customer.PostalAddress = sections.GetValueOrDefault("Почтовый адрес");
            tender.Customer.Location = sections.GetValueOrDefault("Место нахождения");
            tender.Customer.ResponsiblePerson = sections.GetValueOrDefault("Ответственное должностное лицо");
            tender.Customer.Email = sections.GetValueOrDefault("Адрес электронной почты");
            tender.Customer.PhoneNumber = sections.GetValueOrDefault("Номер контактного телефона");
            tender.Customer.Region = sections.GetValueOrDefault("Регион");
            tender.Customer.AdditionalInformation = sections.GetValueOrDefault("Дополнительная информация");

            tender.ContractPrice.StartPrice = ParseDecimal(
                sections.GetValueOrDefault("Начальная (максимальная) цена контракта"));
            tender.ContractPrice.Currency = sections.GetValueOrDefault("Валюта")
                ?? "РОССИЙСКИЙ РУБЛЬ";
            tender.ContractPrice.IKZ = sections.GetValueOrDefault("Идентификационный код закупки (ИКЗ)");

            tender.TenderType = sections.GetValueOrDefault("Способ определения поставщика (подрядчика, исполнителя)");
            tender.Stage = sections.GetValueOrDefault("Этап закупки");
            tender.Title = sections.GetValueOrDefault("Наименование объекта закупки")
                ?? sections.GetValueOrDefault("Объект закупки")
                ?? tender.TenderType;

            if (!string.IsNullOrEmpty(tender.TenderType))
            {
                var lawMatch = Regex.Match(tender.TenderType, @"(\d{2,3}-ФЗ)");
                if (lawMatch.Success)
                    tender.LawType = lawMatch.Groups[1].Value;
            }
            var headerNode = doc.DocumentNode
    .SelectSingleNode("//div[contains(@class, 'cardMainInfo__title')]");
            if (headerNode != null)
            {
                var lawMatch = Regex.Match(headerNode.InnerText, @"(\d{2,3}-ФЗ)");
                if (lawMatch.Success)
                    tender.LawType = lawMatch.Groups[1].Value;
            }

        }
        private static decimal? ParseDecimal(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            var cleaned = Regex.Replace(raw, @"[^\d,.]", "");
            cleaned = cleaned.Replace(",", ".");

            if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
                return result;

            return null;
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
