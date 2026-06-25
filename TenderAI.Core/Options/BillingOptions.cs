namespace TenderAI.Core.Options
{
    public class BillingOptions
    {
        public decimal ProMonthlyPriceRub { get; set; } = 699m;
        public string Currency { get; set; } = "RUB";
        public string ProProductCode { get; set; } = "pro_month";
        public int ProMonths { get; set; } = 1;
    }
}
