using FleetCheck.Application.Authorization;
using FleetCheck.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>The signed-in user's organisation dashboard (specs/dashboard.md, Demo v1); the organisation is the token's.</summary>
[ApiController]
[Route("api/dashboard")]
[Produces("application/json")]
public sealed class DashboardController(GetDashboard getDashboard) : ControllerBase
{
    /// <summary>
    /// Compliance counts, due items by obligation and the next 30 days; archived vehicles left out. 403 for a platform
    /// user, who has no organisation.
    /// </summary>
    [Authorize(Policy = Permissions.DashboardRead)]
    [HttpGet]
    [ProducesResponseType<DashboardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<DashboardResponse>> Get(CancellationToken cancellationToken) =>
        Ok(await getDashboard.ExecuteAsync(cancellationToken));
}
