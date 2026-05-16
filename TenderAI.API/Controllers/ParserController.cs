using Microsoft.AspNetCore.Mvc;
using TenderAI.Infrastructure.Jobs;

[ApiController]
[Route("api/test")]
public class TestController : ControllerBase
{
    private readonly SearchPagesJob _job;
    public TestController(SearchPagesJob job)
    {
        _job = job;
    }
    [HttpGet("Parser")]
    public async Task<IActionResult> Run()
    {
        return Ok(await _job.Run());
    }
}
