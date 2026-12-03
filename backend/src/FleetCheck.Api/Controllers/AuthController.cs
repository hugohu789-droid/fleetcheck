using FleetCheck.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(Login login, GetSignedInUser getSignedInUser) : ControllerBase
{
    /// <summary>Sign in with email and password (FR-A1); returns a 15-minute access token (FR-A2).</summary>
    // Anonymous on purpose: this is how a user gets a token in the first place.
    [AllowAnonymous]
    [HttpPost("login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<AccessTokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        return Ok(await login.ExecuteAsync(request, cancellationToken));
    }

    /// <summary>The signed-in user, their roles and their permissions.</summary>
    // Any signed-in user, about themselves: no permission code fits (signed-in-only allow-list in
    // Architecture.Tests/EndpointTests, docs/backend.md).
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<SignedInUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<SignedInUserResponse>> Me(CancellationToken cancellationToken)
    {
        return Ok(await getSignedInUser.ExecuteAsync(cancellationToken));
    }
}
