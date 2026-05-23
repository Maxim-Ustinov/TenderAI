namespace TenderAI.Core.DTOs
{
    public class ParserFieldHealthStats
    {
        public int Extracted { get; set; }
        public int Missing { get; set; }
        public int Total => Extracted + Missing;
        public double ExtractionPercent => Total == 0 ? 0 : Math.Round(Extracted * 100.0 / Total, 1);
    }
}
