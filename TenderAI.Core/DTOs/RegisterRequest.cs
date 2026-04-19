using System.ComponentModel.DataAnnotations;
public class RegisterRequest
{
    [Required(ErrorMessage = "Email обязателен")]
    [RegularExpression(
        @"^[a-zA-Z0-9._-]+@(mail\.ru|gmail\.com|yandex\.ru)$",
        ErrorMessage = "Разрешены только @mail.ru, @gmail.com, @yandex.ru")]
    public string Email { get; set; }


    [Required(ErrorMessage = "Имя обязательно")]
    [MaxLength(24, ErrorMessage = "Максимум 24 символа")]
    [RegularExpression(@"^\S+$", ErrorMessage = "Без пробелов")]
    public string Name { get; set; }


    [Required(ErrorMessage = "Пароль обязателен")]
    [MinLength(8, ErrorMessage = "Минимум 8 символов")]
    [RegularExpression(
        @"^[a-zA-Z0-9!@#$%^&*]+$",
        ErrorMessage = "Только латиница, цифры и спецсимволы")]
    public string Password { get; set; }
}