using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Services;
using Microsoft.AspNetCore.RateLimiting;
using TenderAI.Core.DTOs;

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
    public IActionResult Register([FromBody] RegisterRequest request)
    {
        var result = _authService.Register(request.Email, request.Name, request.Password);
        return Ok(new
    {
            Token = result.Token,
            User = new UserDTO
            {
                Id = result.User.Id,
                Email = result.User.Email,
                Name = result.User.Name,
                NotificationsEnabled = true,
                CreatedAt = result.User.CreatedAt
            }
        });
    }

    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        var result = _authService.Login(request.Email, request.Password);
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
                    NotificationsEnabled = result.User.NotificationsEnabled,
                    CreatedAt = result.User.CreatedAt
                }
            });
        }
    }
}