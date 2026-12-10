using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// The vehicles of the signed-in user's own organisation (FR-V0, FR-V1; specs/vehicles.md, Demo v1). The organisation
/// is the token's (SPEC 7.1 rule 1): no request carries one.
/// </summary>
[ApiController]
[Route("api/vehicles")]
[Produces("application/json")]
public sealed class VehiclesController(ListVehicles listVehicles, GetVehicle getVehicle) : ControllerBase
{
    /// <summary>One page of the organisation's vehicles, searched, filtered and sorted; archived ones only when asked for.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<VehicleSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<PagedResponse<VehicleSummaryResponse>>> List([FromQuery] ListVehiclesRequest request, CancellationToken cancellationToken) =>
        Ok(await listVehicles.ExecuteAsync(request, cancellationToken));

    /// <summary>One vehicle of the organisation with its records and readings; 404 for another organisation's, as for an ID that does not exist.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await getVehicle.ExecuteAsync(id, cancellationToken));
}
