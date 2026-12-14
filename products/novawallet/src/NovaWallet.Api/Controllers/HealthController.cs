using Microsoft.AspNetCore.Mvc;

namespace NovaWallet.Api.Controllers;

/// <summary>Section 11.3. NovaWallet has no database of its own; readiness depends only on the process being up.</summary>
[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet("live")]
    public IActionResult Live() => Ok(new { status = "live" });

    [HttpGet("ready")]
    public IActionResult Ready() => Ok(new { status = "ready" });
}
