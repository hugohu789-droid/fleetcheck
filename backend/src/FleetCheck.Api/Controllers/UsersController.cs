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
public sealed class UsersController(ListUsers listUsers, GetUser getUser, UpdateUser updateUser) : ControllerBase
{
    /// <summary>One page of the organisation's users, in display name order.</summary>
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
    /// Rename a user of the organisation, with the row version read; 409 when the user changed since then, 404 for
    /// a user of another organisation, as for an ID that does not exist.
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
}
