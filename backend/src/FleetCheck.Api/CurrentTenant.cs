using FleetCheck.Application.Common;

namespace FleetCheck.Api;

/// <summary>
/// The current organisation (SPEC 7.1 rule 1): from an open <see cref="TenantScope"/> (jobs, imports,
/// and the platform endpoints that name an organisation in their route, rule 1's exception),
/// otherwise from the <c>tenant_id</c> claim of the signed-in user's token. Never from request input.
/// </summary>
internal sealed class CurrentTenant(IHttpContextAccessor httpContextAccessor) : ICurrentTenant
{
    public Guid? TenantId
    {
        get
        {
            var fromToken = Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimNames.TenantId)?.Value, out var id)
                ? id
                : (Guid?)null;
            var fromScope = TenantScope.Current;

            // A scope is for code whose user belongs to no organisation: a job, or the Super Admin on a platform
            // endpoint. One that names another organisation inside an organisation user's request would let that
            // request reach another organisation's data, so it is refused rather than letting either side win.
            if (fromScope is not null && fromToken is not null && fromScope != fromToken)
            {
                throw new InvalidOperationException("A tenant scope for another organisation was opened inside a signed-in request.");
            }

            return fromScope ?? fromToken;
        }
    }
}
