using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Organisations;
using FleetCheck.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// One organisation's users, for the Super Admin (specs/users.md, An organisation's users). Platform endpoints of SPEC
/// 7.1 rule 1's exception: the organisation comes from the route, only a platform permission no organisation role has
/// reaches them, and a user of another organisation is 404. A shared account is refused with 403 on every write (FR-A4).
/// </summary>
[ApiController]
[Route("api/platform/organisations/{organisationId:guid}/users")]
[Produces("application/json")]
[Authorize(Policy = Permissions.TenantManage)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class PlatformOrganisationUsersController(
    ListOrganisationUsers listUsers,
    GetOrganisationUser getUser,
    AddOrganisationAdmin addAdmin,
    DisableOrganisationUser disableUser,
    EnableOrganisationUser enableUser,
    ResetOrganisationUserPassword resetPassword) : ControllerBase
{
    /// <summary>One page of the organisation's users: searched, filtered by status and role, sorted.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PagedResponse<UserResponse>>> List(Guid organisationId, [FromQuery] ListUsersRequest request, CancellationToken cancellationToken) =>
        Ok(await listUsers.ExecuteAsync(organisationId, request, cancellationToken));

    /// <summary>One user of the organisation.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Get(Guid organisationId, Guid id, CancellationToken cancellationToken) =>
        Ok(await getUser.ExecuteAsync(organisationId, id, cancellationToken));

    /// <summary>
    /// Adds an Org Admin with a temporary password, returned once (FR-U1); 400 on <c>email</c> when any organisation
    /// user or platform user has it.
    /// </summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPost]
    [ProducesResponseType<UserWithPasswordResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<UserWithPasswordResponse>> Add(Guid organisationId, AddOrganisationAdminRequest request, CancellationToken cancellationToken)
    {
        var created = await addAdmin.ExecuteAsync(organisationId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { organisationId, id = created.User.Id }, created);
    }

    /// <summary>Disables a user, ending all their sessions; 409 for the last active Org Admin or a stale version.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPost("{id:guid}/disable")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Disable(Guid organisationId, Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await disableUser.ExecuteAsync(organisationId, id, request, cancellationToken));

    /// <summary>Lets a disabled user sign in again; 409 for a stale version.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPost("{id:guid}/enable")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Enable(Guid organisationId, Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await enableUser.ExecuteAsync(organisationId, id, request, cancellationToken));

    /// <summary>Gives a user a new temporary password, returned once, and ends their sessions; 409 for a stale version.</summary>
    [Authorize(Policy = Permissions.TenantManage)]
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType<UserWithPasswordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserWithPasswordResponse>> ResetPassword(Guid organisationId, Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await resetPassword.ExecuteAsync(organisationId, id, request, cancellationToken));
}
