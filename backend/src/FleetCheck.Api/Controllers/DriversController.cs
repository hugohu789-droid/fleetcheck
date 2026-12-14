using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>The drivers of the signed-in user's own organisation (FR-V4). The organisation is the token's (SPEC 7.1 rule 1).</summary>
[ApiController]
[Route("api/drivers")]
[Produces("application/json")]
public sealed class DriversController(
    ListDrivers listDrivers,
    GetDriver getDriver,
    CreateDriver createDriver,
    UpdateDriver updateDriver,
    ArchiveDriver archiveDriver,
    RestoreDriver restoreDriver,
    LinkDriver linkDriver,
    SetDriverLicence setLicence) : ControllerBase
{
    /// <summary>One page of the organisation's drivers: active ones, unless archived ones are asked for.</summary>
    [Authorize(Policy = Permissions.DriverRead)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<DriverResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<PagedResponse<DriverResponse>>> List([FromQuery] ListDriversRequest request, CancellationToken cancellationToken) =>
        Ok(await listDrivers.ExecuteAsync(request, cancellationToken));

    /// <summary>One driver with their assignments; 404 for another organisation's, as for an ID that does not exist.</summary>
    [Authorize(Policy = Permissions.DriverRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await getDriver.ExecuteAsync(id, cancellationToken));

    /// <summary>Add a driver.</summary>
    [Authorize(Policy = Permissions.DriverWrite)]
    [HttpPost]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> Create(CreateDriverRequest request, CancellationToken cancellationToken)
    {
        var driver = await createDriver.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = driver.Id }, driver);
    }

    /// <summary>Rename a driver, with the row version read; 409 when the driver changed since then.</summary>
    [Authorize(Policy = Permissions.DriverWrite)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> Update(Guid id, UpdateDriverRequest request, CancellationToken cancellationToken) =>
        Ok(await updateDriver.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Archive a driver, ending their open assignments today.</summary>
    [Authorize(Policy = Permissions.DriverWrite)]
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> Archive(Guid id, DriverVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await archiveDriver.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Make an archived driver active again; their old assignments stay ended.</summary>
    [Authorize(Policy = Permissions.DriverWrite)]
    [HttpPost("{id:guid}/restore")]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> Restore(Guid id, DriverVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await restoreDriver.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Link a driver to a user of the organisation, or unlink them; 400 on <c>userId</c> when the user has another driver.</summary>
    /// <remarks>Both policies: the link decides which vehicles the user works with (FR-V4).</remarks>
    [Authorize(Policy = Permissions.DriverWrite)]
    [Authorize(Policy = Permissions.UserWrite)]
    [HttpPut("{id:guid}/user")]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> LinkUser(Guid id, LinkDriverRequest request, CancellationToken cancellationToken) =>
        Ok(await linkDriver.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Set the expiry date of a driver's licence, or clear it with null; 409 when the driver changed since the version read.</summary>
    [Authorize(Policy = Permissions.DriverWrite)]
    [HttpPut("{id:guid}/licence")]
    [ProducesResponseType<DriverDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<DriverDetailResponse>> SetLicence(Guid id, SetLicenceRequest request, CancellationToken cancellationToken) =>
        Ok(await setLicence.ExecuteAsync(id, request, cancellationToken));
}
