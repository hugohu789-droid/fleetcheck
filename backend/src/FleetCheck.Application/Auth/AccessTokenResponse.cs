namespace FleetCheck.Application.Auth;

/// <summary>A signed access token (FR-A2), sent as <c>Authorization: Bearer &lt;token&gt;</c>.</summary>
/// <param name="AccessToken">The JWT. The front end must keep it in memory only, never in browser storage (SPEC 6.3).</param>
/// <param name="TokenType">Always <c>Bearer</c>.</param>
/// <param name="ExpiresAt">When the token stops being accepted (UTC).</param>
public sealed record AccessTokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);
