using Microsoft.AspNetCore.Mvc;
using TenderAI.Infrastructure.ExternalServices; 

[ApiController]
[Route("api/test")]

public class TestController : ControllerBase
{
    private readonly Parser _parser;
    public TestController(Parser parser)
    {
        _parser = parser;
    }
    [HttpGet("Parser")]
    public async Task<IActionResult> UnParse()
    {
        return Ok(await _parser.UnParse());
    }
}
