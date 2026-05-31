using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TenderAI.Core.Constants;
using TenderAI.Core.DTOs;
using TenderAI.Core.Interfaces;

[ApiController]
[Route("api/customers")]
[Authorize]
public class CustomerController : ControllerBase
{
    private readonly ICustomerProfileRepository _customers;
    private readonly IUserRepository _users;

    public CustomerController(ICustomerProfileRepository customers, IUserRepository users)
    {
        _customers = customers;
        _users = users;
    }

    [HttpGet("{inn}")]
    public async Task<ActionResult<CustomerAnalyticsDTO>> GetByInn(string inn)
    {
        var normalizedInn = NormalizeInn(inn);
        if (string.IsNullOrWhiteSpace(normalizedInn))
            return BadRequest(new { error = "invalid_inn" });

        var profile = await _customers.GetByInnAsync(normalizedInn);
        if (profile == null)
            return NotFound(new { error = "customer_not_found" });

        var userId = Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var user = _users.GetById(userId);
        var includeStats = PlanLimits.HasActivePro(user);

        return Ok(CustomerAnalyticsDTO.FromEntity(profile, includeStats));
    }

    private static string NormalizeInn(string inn)
    {
        return System.Text.RegularExpressions.Regex.Replace(inn ?? "", @"\D+", "");
    }
}
