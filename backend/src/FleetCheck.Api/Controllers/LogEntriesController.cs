using FleetCheck.Application.Authorization;
using FleetCheck.Application.LogEntries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// What was done to and spent on the vehicles the signed-in user sees (specs/maintenance-and-usage.md, "Vehicle log",
/// task 2). The organisation is the token's (SPEC 7.1 rule 1).
/// </summary>
/// <remarks>
/// Every entry is of a vehicle, so each endpoint needs <c>vehicle:read</c>. Costs and maintenance share these endpoints, and
/// which of the two an entry needs depends on its type, so the use case checks that one (<see cref="LogEntryPermissions"/>): 403.
/// </remarks>
[ApiController]
[Route("api/log-entries")]
[Produces("application/json")]
public sealed class LogEntriesController(
    ListLogEntries listLogEntries,
    CreateLogEntry createLogEntry,
    UpdateLogEntry updateLogEntry,
    RemoveLogEntry removeLogEntry) : ControllerBase
{
    /// <summary>One page of the entries the caller may see, filtered and sorted, and the total amount of all that match.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpGet]
    [ProducesResponseType<LogEntryListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<LogEntryListResponse>> List([FromQuery] ListLogEntriesRequest request, CancellationToken cancellationToken) =>
        Ok(await listLogEntries.ExecuteAsync(request, cancellationToken));

    /// <summary>
    /// Add an entry to a vehicle; without <c>vehicle:write</c> only to one assigned to the driver linked to the caller (403
    /// otherwise). A reading on an entry of today is added to the vehicle's readings; a lower one is 400 on <c>odometerKm</c>.
    /// </summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpPost]
    [ProducesResponseType<LogEntryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<LogEntryResponse>> Create(CreateLogEntryRequest request, CancellationToken cancellationToken)
    {
        // No endpoint reads one entry, so the Location is the vehicle's entries.
        var entry = await createLogEntry.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(List), new { vehicleId = entry.Vehicle.Id }, entry);
    }

    /// <summary>
    /// Change an entry, with the row version read (409 when it changed since). Without <c>vehicle:write</c> only one's own,
    /// within 7 days, on a vehicle still assigned to the caller (403 otherwise).
    /// </summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<LogEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LogEntryResponse>> Update(Guid id, UpdateLogEntryRequest request, CancellationToken cancellationToken) =>
        Ok(await updateLogEntry.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Remove an entry from every list and total; whose, as for changing one. A reading it added stays.</summary>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpPost("{id:guid}/remove")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Remove(Guid id, RemoveLogEntryRequest request, CancellationToken cancellationToken)
    {
        await removeLogEntry.ExecuteAsync(id, request, cancellationToken);
        return NoContent();
    }
}
