using FleetCheck.Application.Drivers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// The signed-in user's own driver licence (specs/vehicles.md, "Driver licences and their reminder"). Signed in is
/// enough: the driver is the one linked to the token's user, never an ID from the request.
/// </summary>
[ApiController]
[Route("api/auth/me/licence")]
[Produces("application/json")]
public sealed class MyLicenceController(MyLicence myLicence) : ControllerBase
{
    /// <summary>The expiry date and what it means today; 404 for a user linked to no active driver.</summary>
    [Authorize]
    [HttpGet]
    [ProducesResponseType<MyLicenceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<MyLicenceResponse>> Get(CancellationToken cancellationToken) =>
        Ok(await myLicence.GetAsync(cancellationToken));

    /// <summary>Set the date, or clear it with null; 409 when the driver changed since the version read.</summary>
    [Authorize]
    [HttpPut]
    [ProducesResponseType<MyLicenceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<MyLicenceResponse>> Set(SetLicenceRequest request, CancellationToken cancellationToken) =>
        Ok(await myLicence.SetAsync(request, cancellationToken));
}
