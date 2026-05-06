using HtmlAgilityPack;
using TenderAI.Core.Entities;
using System.Text.RegularExpressions;
using System.Globalization;
using TenderAI.Core.Constants;

namespace TenderAI.Infrastructure.ExternalServices
{
    public class HtmlParser
    {
        private void EnrichFrom44(Tender tender, HtmlDocument doc)
        {
            var sections = ExtractSections44(doc);
            if (sections.Count == 0) return;
            tender.Customer ??= new Customer();
            tender.TenderProcedure ??= new TenderProcedure();
            tender.ContractPrice ??= new ContractPrice();

            tender.Customer.Organization ??= sections.GetValueOrDefault("Организация, осуществляющая размещение");
            tender.Customer.PostalAddress = sections.GetValueOrDefault("Почтовый адрес");
            tender.Customer.Location = sections.GetValueOrDefault("Место нахождения");
            tender.Customer.ResponsiblePerson = sections.GetValueOrDefault("Ответственное должностное лицо");
            tender.Customer.Email = sections.GetValueOrDefault("Адрес электронной почты");
            tender.Customer.PhoneNumber = sections.GetValueOrDefault("Номер контактного телефона");
            tender.Customer.Region = sections.GetValueOrDefault("Регион");
            tender.Customer.AdditionalInformation = sections.GetValueOrDefault("Дополнительная информация");
            tender.RegionCode = RegionMap.GetCode(tender.Customer.Region);

            tender.ContractPrice.StartPrice ??= ParseDecimal(
    sections.GetValueOrDefault("Начальная (максимальная) цена контракта")
    ?? sections.GetValueOrDefault("Максимальное значение цены контракта"));
            tender.ContractPrice.Currency ??= sections.GetValueOrDefault("Валюта")
                ?? "РОССИЙСКИЙ РУБЛЬ";
            tender.ContractPrice.IKZ = sections.GetValueOrDefault("Идентификационный код закупки (ИКЗ)");

            tender.TenderType ??= sections.GetValueOrDefault("Способ определения поставщика (подрядчика, исполнителя)");
            tender.Stage ??= sections.GetValueOrDefault("Этап закупки");
            tender.Title ??= sections.GetValueOrDefault("Наименование объекта закупки")
                ?? sections.GetValueOrDefault("Объект закупки")
                ?? tender.TenderType;

            tender.TenderProcedure.ApplicationStartAt = ParseDate(
                sections.GetValueOrDefault("Дата и время начала срока подачи заявок"));

            tender.TenderProcedure.ApplicationDeadline = ParseDate(
                sections.GetValueOrDefault("Дата и время окончания срока подачи заявок"));

            tender.TenderProcedure.ProposalDate = ParseDate(
                sections.GetValueOrDefault("Дата проведения процедуры подачи предложений о цене контракта либо о сумме цен единиц товара, работы, услуги"));

            tender.TenderProcedure.DeterminingSupplierTime = ParseDate(
                sections.GetValueOrDefault("Дата подведения итогов определения поставщика (подрядчика, исполнителя)"));


        }

        private void EnrichFrom223(Tender tender, HtmlDocument doc)
        {
            var sections = ExtractSections223(doc);
            if (sections.Count == 0) return;
            tender.Customer ??= new Customer();
            tender.TenderProcedure ??= new TenderProcedure();
            tender.ContractPrice ??= new ContractPrice();

            // --- Customer ---
            tender.Customer.Organization = sections.GetValueOrDefault("Наименование организации");
            tender.Customer.Location = sections.GetValueOrDefault("Место нахождения");
            tender.Customer.PostalAddress = sections.GetValueOrDefault("Почтовый адрес");
            tender.Customer.ResponsiblePerson = sections.GetValueOrDefault("Контактное лицо");
            tender.Customer.Email = sections.GetValueOrDefault("Адрес электронной почты");
            tender.Customer.PhoneNumber = sections.GetValueOrDefault("Контактный телефон");
            // Region, AdditionalInformation, RegionCode → null (нет в 223-ФЗ)

            // --- Title и TenderType ---
            tender.TenderType = sections.GetValueOrDefault("Способ осуществления закупки");
            tender.Title = sections.GetValueOrDefault("Наименование закупки") ?? tender.TenderType;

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
                sections.GetValueOrDefault("Дата начала срока подачи заявок"));

            tender.TenderProcedure.ApplicationDeadline = ParseDate(
                sections.GetValueOrDefault("Дата и время окончания срока подачи заявок (по местному времени заказчика)"));

            tender.TenderProcedure.DeterminingSupplierTime = ParseDate(
                sections.GetValueOrDefault("Дата подведения итогов"));
            // ProposalDate → null (нет в 223-ФЗ)
            if (tender.TenderProcedure.ApplicationStartAt == null
            && tender.TenderProcedure.ApplicationDeadline == null
            && tender.TenderProcedure.DeterminingSupplierTime == null
            && tender.TenderProcedure.ProposalDate == null)
            {
                tender.TenderProcedure = null;
            }

        }


        public void EnrichTender(Tender tender, string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            if (tender.LawType == "223-ФЗ")
                EnrichFrom223(tender, doc);
            else
                EnrichFrom44(tender, doc);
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
                var value = valueNode?.InnerText.Trim();
                if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(value))
                    result[title] = value;
            }
            return result;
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
