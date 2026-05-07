using System.ComponentModel.DataAnnotations;

namespace TenderAI.Core.DTOs
{
    public class SendCodeRequest
    {
        [Required(ErrorMessage = "Email обязателен")]
        [EmailAddress]
        public string Email { get; set; } = null!;

        public string? CaptchaToken { get; set; }
    }
}
