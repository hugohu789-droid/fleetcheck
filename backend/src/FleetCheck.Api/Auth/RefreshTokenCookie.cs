using FleetCheck.Application.Auth;

namespace FleetCheck.Api.Auth;

/// <summary>
/// The refresh token cookie (SPEC 6.3): HttpOnly so scripts cannot read it, Secure so it never travels
/// over plain HTTP, SameSite=Strict so another site cannot make the browser send it, and limited to
/// <c>/api/auth</c> so no other request carries it.
/// </summary>
/// <remarks>
/// The <c>__Secure-</c> prefix makes browsers refuse the cookie unless it is Secure and set over HTTPS, so
/// a plain-HTTP page cannot plant one. (<c>__Host-</c> would also need path <c>/</c>.) Chrome and Firefox
/// treat http://localhost as secure, so Docker Compose works with them.
/// </remarks>
internal static class RefreshTokenCookie
{
    public const string Name = "__Secure-fleetcheck-refresh";

    public const string Path = "/api/auth";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, IssuedRefreshToken token) =>
        response.Cookies.Append(Name, token.Value, Options(token.ExpiresAt));

    /// <summary>Tells the browser to drop the cookie (same name, path and flags, expired).</summary>
    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(expires: null));

    private static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expires,
        IsEssential = true,
    };
}
