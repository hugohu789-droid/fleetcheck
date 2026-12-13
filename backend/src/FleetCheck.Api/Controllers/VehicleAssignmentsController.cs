using FleetCheck.Application.Authorization;
using FleetCheck.Application.Drivers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>Who drives which vehicle of the signed-in user's own organisation (FR-V4).</summary>
[ApiController]
[Route("api/vehicle-assignments")]
[Produces("application/json")]
public sealed class VehicleAssignmentsController(AssignVehicle assignVehicle, EndAssignment endAssignment, ReturnVehicle returnVehicle) : ControllerBase
{
    /// <summary>Assign a vehicle to a driver from today or an earlier day; 409 when they already have it now.</summary>
    [Authorize(Policy = Permissions.VehicleAssign)]
    [HttpPost]
    [ProducesResponseType<VehicleAssignmentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<VehicleAssignmentResponse>> Assign(AssignVehicleRequest request, CancellationToken cancellationToken)
    {
        // No endpoint reads one assignment, so the Location is the vehicle's history.
        var assignment = await assignVehicle.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(VehiclesController.Assignments), "Vehicles", new { id = assignment.Vehicle.Id }, assignment);
    }

    /// <summary>End an assignment today or on an earlier day; 409 when it has ended already.</summary>
    [Authorize(Policy = Permissions.VehicleAssign)]
    [HttpPost("{id:guid}/end")]
    [ProducesResponseType<VehicleAssignmentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<VehicleAssignmentResponse>> End(Guid id, EndAssignmentRequest request, CancellationToken cancellationToken) =>
        Ok(await endAssignment.ExecuteAsync(id, request, cancellationToken));

    /// <summary>
    /// Return a vehicle assigned to the signed-in user, today, with its last odometer reading if given; 409 when it has
    /// ended already, 404 for any other driver's assignment.
    /// </summary>
    [Authorize(Policy = Permissions.VehicleReturn)]
    [HttpPost("{id:guid}/return")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Return(Guid id, ReturnVehicleRequest request, CancellationToken cancellationToken)
    {
        await returnVehicle.ExecuteAsync(id, request, cancellationToken);
        return NoContent();
    }
}
