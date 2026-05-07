using System.ComponentModel.DataAnnotations;
namespace TenderAI.Core.DTOs
{
public class RegisterRequest
{
    [Required(ErrorMessage = "Email обязателен")]
    [EmailAddress]
    public string Email { get; set; }


    [Required(ErrorMessage = "Имя обязательно")]
    [MaxLength(24, ErrorMessage = "Максимум 24 символа")]
    public string Name { get; set; }


    [Required(ErrorMessage = "Пароль обязателен")]
    [MinLength(8, ErrorMessage = "Минимум 8 символов")]
    [RegularExpression(
        @"^[a-zA-Z0-9!@#$%^&*]+$",
        ErrorMessage = "Только латиница, цифры и спецсимволы")]
    public string Password { get; set; }


    [Required(ErrorMessage = "Код обязателен")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Код должен состоять из 6 цифр")]
    public string Code { get; set; }
}
}