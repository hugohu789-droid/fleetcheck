using FleetCheck.Application.Common;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;
using FleetCheck.Infrastructure.Persistence;

namespace FleetCheck.Infrastructure.Logs;

/// <summary>
/// Rows of <c>security_log</c> (an organisation's events, tenant-owned) and <c>platform_security_log</c> (events
/// with no organisation), SPEC FR-L2.
/// </summary>
internal sealed class SecurityLog(FleetCheckDbContext db, ICurrentTenant currentTenant, IRequestInfo request, TimeProvider time) : ISecurityLog
{
    public void Add(SecurityEvent securityEvent)
    {
        // TenantOwnershipInterceptor sets tenant_id from the current tenant when the caller saves, not from the
        // event. Refusing a mismatch here means the row is always stored as the event's own organisation's, and a
        // platform event never lands in an organisation's table.
        var current = currentTenant.TenantId;
        if (current != securityEvent.TenantId)
        {
            throw new InvalidOperationException(
                "A security event must be added inside its own organisation's tenant scope, and a platform event with no tenant.");
        }

        var now = time.GetUtcNow();
        SecurityLogEntryBase entry = securityEvent.TenantId is null
            ? new PlatformSecurityLogEntry(securityEvent.UserId, now, securityEvent.Type, securityEvent.Reason, request.ClientIp, request.UserAgent)
            : new SecurityLogEntry(securityEvent.UserId, now, securityEvent.Type, securityEvent.Reason, request.ClientIp, request.UserAgent);
        db.Add(entry);
    }

    public async Task RecordAsync(SecurityEvent securityEvent)
    {
        // The save below would write anything else the context is tracking, such as half of a change that is
        // being refused. A caller records a refusal only once its own work is rolled back or never started.
        if (db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("A security event is recorded on its own: something else is waiting to be saved.");
        }

        using var _ = securityEvent.TenantId is { } tenantId ? TenantScope.For(tenantId) : null;
        Add(securityEvent);

        // CancellationToken.None, not the request's: docs/backend.md asks for the request's token on every EF Core
        // call, but a caller who drops the connection as soon as it is refused must not keep the refusal out of
        // the log (SPEC FR-L2).
        await db.SaveChangesAsync(CancellationToken.None);
    }
}
