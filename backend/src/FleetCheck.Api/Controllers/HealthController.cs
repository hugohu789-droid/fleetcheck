using FleetCheck.Application.Health;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

[ApiController]
[Route("api/health")]
[Produces("application/json")]
public sealed class HealthController(GetHealth getHealth) : ControllerBase
{
    // Anonymous on purpose: container probes and the home page call it before anyone signs in,
    // and it returns no tenant data.
    // Always 200 while the API runs: a sleeping or unreachable database is reported in the body
    // ("degraded"), so a liveness probe does not restart a healthy API container.
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<HealthDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HealthDto>> Get(CancellationToken cancellationToken)
    {
        return Ok(await getHealth.ExecuteAsync(cancellationToken));
    }
}
