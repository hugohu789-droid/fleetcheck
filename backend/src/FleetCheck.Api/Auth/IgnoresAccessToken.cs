using System.Security.Claims;

namespace FleetCheck.Api.Auth;

/// <summary>
/// An anonymous endpoint that must not see any access token sent with the request: the request is treated as
/// signed out, whatever its Authorization header holds.
/// </summary>
/// <remarks>
/// Authentication runs on every request, anonymous ones included, so without this sign-in would get the tenant
/// and user of any valid token the caller sends (the web app sends one whenever it holds one). Sign-in writes to
/// the organisation of the account it finds (SPEC FR-L2), and CurrentTenant refuses a scope for another
/// organisation than the token's, so a signed-in user of one organisation trying another organisation's user's
/// email would get 500 where any other email gets 401: a way to learn which emails exist (FR-A1).
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class IgnoresAccessTokenAttribute : Attribute;

internal static class IgnoresAccessTokenMiddleware
{
    /// <summary>Right after UseAuthentication: replaces the user with a signed-out one on endpoints marked <see cref="IgnoresAccessTokenAttribute"/>.</summary>
    public static IApplicationBuilder UseIgnoresAccessToken(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<IgnoresAccessTokenAttribute>() is not null)
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            }

            return next(context);
        });
}
