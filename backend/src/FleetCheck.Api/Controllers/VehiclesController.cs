using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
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
public sealed class VehiclesController(
    ListVehicles listVehicles,
    GetVehicle getVehicle,
    CreateVehicle createVehicle,
    UpdateVehicle updateVehicle,
    ChangeVehicleStatus changeVehicleStatus,
    AddComplianceRecord addComplianceRecord,
    AddRecordCost addRecordCost,
    AddOdometerReading addOdometerReading,
    ListVehicleAssignments listAssignments) : ControllerBase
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

    /// <summary>Add a vehicle to the organisation, in service or off the road; 400 on <c>plate</c> when the organisation already has that plate.</summary>
    [Authorize(Policy = Permissions.VehicleWrite)]
    [HttpPost]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> Create(CreateVehicleRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await createVehicle.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = vehicle.Id }, vehicle);
    }

    /// <summary>
    /// Edit a vehicle's facts, with the row version read; 409 when it changed since then, 404 for another
    /// organisation's vehicle, as for an ID that does not exist.
    /// </summary>
    [Authorize(Policy = Permissions.VehicleWrite)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> Update(Guid id, UpdateVehicleRequest request, CancellationToken cancellationToken) =>
        Ok(await updateVehicle.ExecuteAsync(id, request, cancellationToken));

    /// <summary>
    /// Change a vehicle's operational status (FR-V9), with the row version read; 400 on <c>operationalStatus</c> for
    /// in service while the vehicle is not road legal (FR-V7), 409 when it changed since it was read.
    /// </summary>
    [Authorize(Policy = Permissions.VehicleWrite)]
    [HttpPost("{id:guid}/status")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> ChangeStatus(Guid id, ChangeVehicleStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await changeVehicleStatus.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Add a compliance record to a vehicle (FR-V2); answers the vehicle with the record in its history.</summary>
    /// <remarks>
    /// Without <c>vehicle:write</c>, only on a vehicle assigned to the driver linked to the caller; 403 otherwise
    /// (specs/vehicles.md, "Drivers and assignments").
    /// </remarks>
    [Authorize(Policy = Permissions.VehicleRecordWrite)]
    [HttpPost("{id:guid}/records")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> AddRecord(Guid id, AddComplianceRecordRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await addComplianceRecord.ExecuteAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, vehicle);
    }

    /// <summary>Add what a compliance record cost, when it has no cost or its was removed; 409 when it has one.</summary>
    /// <remarks>
    /// It becomes a log entry, so it also needs <c>cost:write</c>, which the use case checks as for every entry
    /// (<see cref="LogEntriesController"/>). On which vehicles, as for records.
    /// </remarks>
    [Authorize(Policy = Permissions.VehicleRead)]
    [HttpPost("{id:guid}/records/{recordId:guid}/cost")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> AddCost(Guid id, Guid recordId, AddRecordCostRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await addRecordCost.ExecuteAsync(id, recordId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, vehicle);
    }

    /// <summary>
    /// Add an odometer reading to a vehicle (FR-V3), taken now; 400 on <c>readingKm</c> when it is lower than the
    /// latest (FR-V3a). On which vehicles, as for records.
    /// </summary>
    [Authorize(Policy = Permissions.VehicleRecordWrite)]
    [HttpPost("{id:guid}/odometer-readings")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<VehicleResponse>> AddReading(Guid id, AddOdometerReadingRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await addOdometerReading.ExecuteAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, vehicle);
    }

    /// <summary>The drivers the vehicle is and was assigned to, current ones first.</summary>
    /// <remarks>Both policies: past drivers are more than the current names everyone who sees the vehicle gets (FR-V4).</remarks>
    [Authorize(Policy = Permissions.VehicleRead)]
    [Authorize(Policy = Permissions.DriverRead)]
    [HttpGet("{id:guid}/assignments")]
    [ProducesResponseType<IReadOnlyList<VehicleAssignmentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<VehicleAssignmentResponse>>> Assignments(Guid id, CancellationToken cancellationToken) =>
        Ok(await listAssignments.ExecuteAsync(id, cancellationToken));
}
