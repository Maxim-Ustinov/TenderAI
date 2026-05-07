namespace TenderAI.Core.Interfaces
{
    public interface ICaptchaValidator
    {
        Task<bool> Validate(string token, string? userIp);
    }
}
