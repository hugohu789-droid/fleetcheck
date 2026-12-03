using FleetCheck.Application.Common;

namespace FleetCheck.Api;

/// <summary>
/// The current organisation (SPEC 7.1 rule 1): from an open <see cref="TenantScope"/> (jobs, imports),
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

            // A scope is for code with no signed-in user. One that names another organisation inside a
            // signed-in request would let that request reach another organisation's data, so it is
            // refused rather than letting either side win.
            if (fromScope is not null && fromToken is not null && fromScope != fromToken)
            {
                throw new InvalidOperationException("A tenant scope for another organisation was opened inside a signed-in request.");
            }

            return fromScope ?? fromToken;
        }
    }
}
