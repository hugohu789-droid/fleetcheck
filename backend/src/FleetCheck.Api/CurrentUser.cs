using FleetCheck.Application.Common;
using FleetCheck.Domain.Logs;

namespace FleetCheck.Api;

/// <summary>Reads the signed-in user's ID from the access token's <c>sub</c> claim, and its kind from the token.</summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimNames.Subject)?.Value, out var id)
            ? id
            : null;

    // An organisation user's token carries its organisation (tenant_id); a platform user's has none (AccessTokenIssuer).
    public ActorKind? Kind =>
        UserId is null ? null
        : httpContextAccessor.HttpContext?.User.FindFirst(ClaimNames.TenantId) is null ? ActorKind.PlatformUser
        : ActorKind.AppUser;

    // The token lists the codes the user's roles grant (PermissionPolicies).
    public bool Holds(string permission) =>
        httpContextAccessor.HttpContext?.User.HasClaim(ClaimNames.Permission, permission) ?? false;
}
