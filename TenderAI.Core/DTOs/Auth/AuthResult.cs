using TenderAI.Core.Entities;
namespace TenderAI.Core.DTOs
{
public class AuthResult
{
    public string Token { get; set; }
    public User User { get; set; }
}
}