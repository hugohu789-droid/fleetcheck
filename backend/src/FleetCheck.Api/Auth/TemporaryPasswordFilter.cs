using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FleetCheck.Api.Auth;

/// <summary>
/// Marks an endpoint an account still on its temporary password may call (specs/auth.md, FR-A1): <c>GET
/// /api/auth/me</c>, change password and logout. Refresh is anonymous, so the filter does not run there.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class AllowedWithTemporaryPasswordAttribute : Attribute;

/// <summary>
/// FR-A1, must change password: a signed-in account still marked "must change password" is refused with 403 by every
/// endpoint not marked <see cref="AllowedWithTemporaryPasswordAttribute"/>, until it changes its password.
/// </summary>
/// <remarks>
/// The mark is read from the database on every request, not from the access token, so it applies at once when set
/// and stops at once when cleared (the spec asks for this). An authorization filter, so it runs before model binding
/// and validation: a refused account learns nothing about the request's shape. Anonymous endpoints are open to
/// anyone, so they are not checked. Only organisation users carry the mark today (platform users answer false).
/// </remarks>
internal sealed class TemporaryPasswordFilter(ICurrentUser currentUser, ICurrentTenant currentTenant)
    : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<AllowedWithTemporaryPasswordAttribute>().Any()
            || metadata.OfType<IAllowAnonymous>().Any()
            || currentUser.UserId is not { } userId)
        {
            return;
        }

        // Resolved only here, after the anonymous endpoints have returned: the filter is built for every request, and
        // building the accounts builds the database context, which must not touch the health check (it answers even
        // with an unusable connection string, HealthEndpointTests).
        var accounts = context.HttpContext.RequestServices.GetRequiredService<IUserAccounts>();
        if (await accounts.MustChangePasswordAsync(userId, currentTenant.TenantId, context.HttpContext.RequestAborted))
        {
            throw new PasswordChangeRequiredException();
        }
    }
}
