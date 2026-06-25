namespace TenderAI.Core.Options
{
    public class YookassaOptions
    {
        public string ShopId { get; set; } = "";
        public string SecretKey { get; set; } = "";
        public string ApiBaseUrl { get; set; } = "https://api.yookassa.ru/v3/";
        public string ReturnUrl { get; set; } = "https://tenderscope.ru/payment/success";
        public bool SendReceipt { get; set; } = false;
        public int VatCode { get; set; } = 1;
    }
}
