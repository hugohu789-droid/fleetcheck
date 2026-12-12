using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Organisations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// The Super Admin's organisations (FR-T1, FR-T5; specs/organisations-and-subscriptions.md, Organisations). These are
/// the platform endpoints of SPEC 7.1 rule 1's exception: the organisation comes from the route, and only a
/// platform permission no organisation role has reaches them.
/// </summary>
[ApiController]
[Route("api/platform/organisations")]
[Produces("application/json")]
[Authorize(Policy = Permissions.TenantManage)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class PlatformOrganisationsController(
    ListOrganisations listOrganisations,
    GetOrganisation getOrganisation,
    CreateOrganisation createOrganisation,
    UpdateOrganisation updateOrganisation,
    ChangeOrganisationStatus changeStatus) : ControllerBase
{
    /// <summary>One page of organisations, by code unless sorted otherwise.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<OrganisationSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PagedResponse<OrganisationSummaryResponse>>> List([FromQuery] ListOrganisationsRequest request, CancellationToken cancellationToken) =>
        Ok(await listOrganisations.ExecuteAsync(request, cancellationToken));

    /// <summary>One organisation.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpGet("{organisationId:guid}")]
    [ProducesResponseType<OrganisationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<OrganisationResponse>> Get(Guid organisationId, CancellationToken cancellationToken) =>
        Ok(await getOrganisation.ExecuteAsync(organisationId, cancellationToken));

    /// <summary>
    /// Creates an organisation in trial and its first Org Admin, whose temporary password is in this answer only
    /// (FR-T5). An email already used gets 400 on <c>firstAdmin.email</c>.
    /// </summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPost]
    [ProducesResponseType<CreatedOrganisationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CreatedOrganisationResponse>> Create(CreateOrganisationRequest request, CancellationToken cancellationToken)
    {
        var created = await createOrganisation.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { organisationId = created.Organisation.Id }, created);
    }

    /// <summary>Edits the organisation's fields, with the row version read; 409 when it changed since.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPut("{organisationId:guid}")]
    [ProducesResponseType<OrganisationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<OrganisationResponse>> Update(Guid organisationId, UpdateOrganisationRequest request, CancellationToken cancellationToken) =>
        Ok(await updateOrganisation.ExecuteAsync(organisationId, request, cancellationToken));

    /// <summary>
    /// Sets the status. Suspending or cancelling ends the users' sessions: their refresh tokens are revoked and they
    /// cannot sign in until the organisation is trial or active again (FR-T1).
    /// </summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPost("{organisationId:guid}/status")]
    [ProducesResponseType<OrganisationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<OrganisationResponse>> ChangeStatus(Guid organisationId, ChangeOrganisationStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await changeStatus.ExecuteAsync(organisationId, request, cancellationToken));
}
