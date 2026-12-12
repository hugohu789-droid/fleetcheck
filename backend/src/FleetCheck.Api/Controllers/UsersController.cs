using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// The users of the signed-in Org Admin's own organisation (FR-U1, FR-U2). The organisation is the token's
/// (SPEC 7.1 rule 1): no request carries one.
/// </summary>
[ApiController]
[Route("api/users")]
[Produces("application/json")]
public sealed class UsersController(
    ListUsers listUsers,
    GetUser getUser,
    CreateUser createUser,
    UpdateUser updateUser,
    DisableUser disableUser,
    EnableUser enableUser,
    ResetUserPassword resetPassword) : ControllerBase
{
    /// <summary>One page of the organisation's users: searched, filtered by status and role, sorted.</summary>
    [Authorize(Policy = Permissions.UserRead)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<PagedResponse<UserResponse>>> List([FromQuery] ListUsersRequest request, CancellationToken cancellationToken) =>
        Ok(await listUsers.ExecuteAsync(request, cancellationToken));

    /// <summary>One user of the organisation; 404 for a user of another organisation, as for an ID that does not exist.</summary>
    [Authorize(Policy = Permissions.UserRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await getUser.ExecuteAsync(id, cancellationToken));

    /// <summary>
    /// Change a user's name, phone, job title and roles, with the row version read; 409 when the user changed since
    /// then or the organisation would lose its last active Org Admin, 404 for a user of another organisation.
    /// </summary>
    [Authorize(Policy = Permissions.UserWrite)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Update(Guid id, UpdateUserRequest request, CancellationToken cancellationToken) =>
        Ok(await updateUser.ExecuteAsync(id, request, cancellationToken));

    /// <summary>
    /// Add a user to the organisation with a temporary password, returned once (FR-U1); 400 on <c>email</c> when any
    /// organisation user or platform user has it.
    /// </summary>
    [Authorize(Policy = Permissions.UserWrite)]
    [HttpPost]
    [ProducesResponseType<UserWithPasswordResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<ActionResult<UserWithPasswordResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var created = await createUser.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.User.Id }, created);
    }

    /// <summary>
    /// Disable a user (FR-U1), ending all their sessions; 400 for oneself, 409 for the last active Org Admin or a stale
    /// version, 403 for a shared account (FR-A4).
    /// </summary>
    [Authorize(Policy = Permissions.UserWrite)]
    [HttpPost("{id:guid}/disable")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Disable(Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await disableUser.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Let a disabled user sign in again (FR-U1); 409 for a stale version, 403 for a shared account (FR-A4).</summary>
    [Authorize(Policy = Permissions.UserWrite)]
    [HttpPost("{id:guid}/enable")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserResponse>> Enable(Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await enableUser.ExecuteAsync(id, request, cancellationToken));

    /// <summary>
    /// Give a user a new temporary password, returned once, which they must change (FR-U1, FR-A1); ends all their
    /// sessions. 409 for a stale version, 403 for a shared account (FR-A4).
    /// </summary>
    [Authorize(Policy = Permissions.UserWrite)]
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType<UserWithPasswordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserWithPasswordResponse>> ResetPassword(Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await resetPassword.ExecuteAsync(id, request, cancellationToken));
}
