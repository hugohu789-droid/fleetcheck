using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using Microsoft.AspNetCore.Authorization;

namespace FleetCheck.Api;

/// <summary>
/// SPEC 3.2: one authorization policy per permission code, named after it, so an endpoint says
/// <c>[Authorize(Policy = Permissions.VehicleWrite)]</c>. A policy is met by a signed-in user whose token
/// carries a <c>permission</c> claim with that code; the token lists the codes the user's roles grant.
/// </summary>
internal static class PermissionPolicies
{
    public static void AddPermissionPolicies(this AuthorizationOptions options)
    {
        foreach (var permission in Permissions.All)
        {
            options.AddPolicy(permission.Code, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(ClaimNames.Permission, permission.Code));
        }
    }
}
