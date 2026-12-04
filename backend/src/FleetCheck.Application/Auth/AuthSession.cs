namespace FleetCheck.Application.Auth;

/// <summary>What sign-in and refresh give the client: an access token for the body, a refresh token for the cookie.</summary>
public sealed record AuthSession(AccessTokenResponse AccessToken, IssuedRefreshToken RefreshToken);
