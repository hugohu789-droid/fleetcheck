using FleetCheck.Api.Auth;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Demo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(
    Login login,
    RefreshSession refreshSession,
    Logout logout,
    ChangePassword changePassword,
    GetSignedInUser getSignedInUser,
    GetDemoAccounts getDemoAccounts) : ControllerBase
{
    /// <summary>
    /// Sign in with email and password (FR-A1); returns a 15-minute access token and sets the 7-day refresh
    /// token cookie (FR-A2).
    /// </summary>
    // Anonymous on purpose: this is how a user gets a token in the first place.
    [AllowAnonymous]
    // Sign-in takes nothing from an access token the caller also sends (IgnoresAccessTokenAttribute).
    [IgnoresAccessToken]
    [HttpPost("login")]
    // The rate limit (FR-A1) runs before every other action filter, validation included, so every attempt counts.
    [ServiceFilter<LoginRateLimitFilter>(Order = int.MinValue)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<ActionResult<AccessTokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var session = await login.ExecuteAsync(request, cancellationToken);
        RefreshTokenCookie.Write(Response, session.RefreshToken);
        return Ok(session.AccessToken);
    }

    /// <summary>
    /// A new access token for the refresh token cookie (FR-A2). The cookie is replaced with the token's
    /// successor; a token used twice ends its whole family.
    /// </summary>
    // Anonymous on purpose: the client refreshes because its access token has expired. The refresh cookie
    // is the credential, checked by the use case.
    [AllowAnonymous]
    [HttpPost("refresh")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<AccessTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<AccessTokenResponse>> Refresh(CancellationToken cancellationToken)
    {
        var session = await refreshSession.ExecuteAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Write(Response, session.RefreshToken);
        return Ok(session.AccessToken);
    }

    /// <summary>Sign out (FR-A3): revokes the refresh token in the cookie and clears the cookie.</summary>
    // Any signed-in user, about their own session: no permission code fits (signed-in-only allow-list in
    // Architecture.Tests/EndpointTests, CLAUDE.md).
    [Authorize]
    [HttpPost("logout")]
    [AllowedWithTemporaryPassword]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await logout.ExecuteAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    /// <summary>
    /// Change the signed-in account's own password (FR-A3). Every other session of the account is signed out;
    /// the one whose refresh cookie comes with the request stays signed in if the cookie is a live token of
    /// this account. Refused for demo accounts (FR-A4).
    /// </summary>
    // Any signed-in account, organisation user or Super Admin, about its own password: no permission code fits
    // (signed-in-only allow-list in Architecture.Tests/EndpointTests, CLAUDE.md).
    [Authorize]
    [HttpPost("change-password")]
    [AllowedWithTemporaryPassword]
    // The rate limit (FR-A3) runs before every other action filter, validation included, so every attempt counts.
    [ServiceFilter<ChangePasswordRateLimitFilter>(Order = int.MinValue)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await changePassword.ExecuteAsync(request, RefreshTokenCookie.Read(Request), cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// The demo accounts and their shared public password, for one-click sign-in on the login page (FR-A4).
    /// 404 when demo mode is off.
    /// </summary>
    // Anonymous on purpose: the login page shows these before anyone has signed in. The accounts and their
    // password are public by design and fixed in code (DemoAccounts); no organisation's data is read.
    [AllowAnonymous]
    [HttpGet("demo-accounts")]
    [ProducesResponseType<IReadOnlyList<DemoAccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public ActionResult<IReadOnlyList<DemoAccountResponse>> DemoAccounts()
    {
        return Ok(getDemoAccounts.Execute());
    }

    /// <summary>The signed-in user, their roles and their permissions.</summary>
    // Any signed-in user, about themselves: no permission code fits (signed-in-only allow-list in
    // Architecture.Tests/EndpointTests, docs/backend.md).
    [Authorize]
    [HttpGet("me")]
    [AllowedWithTemporaryPassword]
    [ProducesResponseType<SignedInUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public async Task<ActionResult<SignedInUserResponse>> Me(CancellationToken cancellationToken)
    {
        return Ok(await getSignedInUser.ExecuteAsync(cancellationToken));
    }
}
