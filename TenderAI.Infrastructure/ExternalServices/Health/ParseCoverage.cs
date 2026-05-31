using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.ExternalServices
{
    public readonly record struct TenderParseCoverage(
        bool RegionFound,
        bool CustomerFound,
        bool DeadlineFound,
        bool ContactsFound,
        bool DocumentsFound,
        bool LotsFound);

    public sealed class ParseCoverageCounter
    {
        public int Total { get; private set; }
        public int RegionFound { get; private set; }
        public int CustomerFound { get; private set; }
        public int DeadlineFound { get; private set; }
        public int ContactsFound { get; private set; }
        public int DocumentsFound { get; private set; }
        public int LotsFound { get; private set; }

        public void Add(Tender tender)
        {
            Add(ParseCoverage.FromTender(tender));
        }

        public void Add(TenderParseCoverage coverage)
        {
            Total++;
            if (coverage.RegionFound) RegionFound++;
            if (coverage.CustomerFound) CustomerFound++;
            if (coverage.DeadlineFound) DeadlineFound++;
            if (coverage.ContactsFound) ContactsFound++;
            if (coverage.DocumentsFound) DocumentsFound++;
            if (coverage.LotsFound) LotsFound++;
        }
    }

    public static class ParseCoverage
    {
        public static TenderParseCoverage FromTender(Tender tender)
        {
            var customer = tender.Customer;

            var regionFound =
                !string.IsNullOrWhiteSpace(tender.RegionCode)
                || !string.IsNullOrWhiteSpace(customer?.Region);

            var customerFound =
                !string.IsNullOrWhiteSpace(customer?.Organization)
                || !string.IsNullOrWhiteSpace(customer?.Inn)
                || !string.IsNullOrWhiteSpace(customer?.Ogrn);

            var deadlineFound = tender.TenderProcedure?.ApplicationDeadline != null;

            var contactsFound =
                !string.IsNullOrWhiteSpace(customer?.Email)
                || !string.IsNullOrWhiteSpace(customer?.PhoneNumber)
                || !string.IsNullOrWhiteSpace(customer?.ResponsiblePerson);

            var documentsFound = tender.Documents.Count > 0;
            var lotsFound = tender.Lots.Count > 0;

            return new TenderParseCoverage(
                regionFound,
                customerFound,
                deadlineFound,
                contactsFound,
                documentsFound,
                lotsFound);
        }

        public static double Percent(int found, int total)
        {
            if (total <= 0) return 0;
            return Math.Round(found * 100.0 / total, 1);
        }

        public static bool IsLowEssentialCoverage(TenderParseCoverage coverage)
        {
            return !coverage.RegionFound
                || !coverage.CustomerFound
                || !coverage.DeadlineFound
                || !coverage.ContactsFound;
        }

        public static IReadOnlyDictionary<string, string?> ToTags(TenderParseCoverage coverage)
        {
            return new Dictionary<string, string?>
            {
                ["regionFound"] = coverage.RegionFound.ToString(),
                ["customerFound"] = coverage.CustomerFound.ToString(),
                ["deadlineFound"] = coverage.DeadlineFound.ToString(),
                ["contactsFound"] = coverage.ContactsFound.ToString(),
                ["documentsFound"] = coverage.DocumentsFound.ToString(),
                ["lotsFound"] = coverage.LotsFound.ToString()
            };
        }
    }
}
