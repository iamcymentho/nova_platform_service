using Microsoft.AspNetCore.Mvc;
using Platform.Infrastructure.EfCore;

namespace Platform.Api.Controllers;

/// <summary>Section 11.3. /health/live has no dependency checks; /health/ready checks the database.</summary>
[ApiController]
[Route("health")]
public sealed class HealthController(LedgerDbContext db) : ControllerBase
{
    [HttpGet("live")]
    public IActionResult Live() => Ok(new { status = "live" });

    [HttpGet("ready")]
    public async Task<IActionResult> Ready(CancellationToken ct)
    {
        try
        {
            return await db.Database.CanConnectAsync(ct) ? Ok(new { status = "ready" }) : StatusCode(503);
        }
        catch
        {
            return StatusCode(503);
        }
    }
}
