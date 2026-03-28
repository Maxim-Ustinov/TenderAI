using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;


[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    public AuthController(AuthService authService)
    {
        _authService = authService;
    }
    [HttpPost("register")]
    public IActionResult Register(string email, string name, string password)
    {
        var result = _authService.Register(email, name, password);
        return Ok(new
    {
            Token = result.Token,
            User = new UserDTO
            {
                Id = result.User.Id,
                Email = result.User.Email,
                Name = result.User.Name,
                CreatedAt = result.User.CreatedAt
            }
        });
    }

    [HttpPost("login")]
    public IActionResult Login(string email, string password)
    {
        var result = _authService.Login(email, password);
        if (result == null)
        {
            return BadRequest("Неверный Email или пароль");
        }
        else
        {
            return Ok(new
            {
                Token = result.Token,
                User = new UserDTO
                {
                    Id = result.User.Id,
                    Email = result.User.Email,
                    Name = result.User.Name,
                    CreatedAt = result.User.CreatedAt
                }
            });
        }
    }
}