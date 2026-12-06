using System.Net;
using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Logs;

/// <summary>
/// A security event to record (SPEC FR-L2). It has no field that could hold an email, password, token, hash or
/// request text: the reason is a code.
/// </summary>
/// <param name="UserId">The user, when known: an organisation user's ID, or a platform user's when <paramref name="TenantId"/> is null.</param>
/// <param name="TenantId">The user's organisation: the row goes to its <c>security_log</c>. Null: <c>platform_security_log</c>.</param>
public sealed record SecurityEvent(SecurityEventType Type, SecurityEventReason? Reason, Guid? UserId, Guid? TenantId);

/// <summary>The security log (SPEC FR-L2). Implemented in Infrastructure.</summary>
/// <remarks>
/// Each row gets the time now, and the client IP and user agent of the current request (<see cref="IRequestInfo"/>).
/// </remarks>
public interface ISecurityLog
{
    /// <summary>
    /// Adds the row to the caller's unit of work, to be saved by the caller's own save, in the caller's transaction
    /// (a success that must not happen without its row). The current tenant must be the event's organisation
    /// (none for a platform event), because the row's organisation is set from it on save; otherwise this throws.
    /// </summary>
    void Add(SecurityEvent securityEvent);

    /// <summary>
    /// Saves the row now, on its own, inside the event's organisation's tenant scope (a refusal, kept whatever
    /// the request does next). Throws if anything else is waiting to be saved, so it never saves someone else's
    /// half-done work.
    /// </summary>
    /// <remarks>
    /// Takes no cancellation token on purpose: a caller who drops the connection must not keep a refusal out of
    /// the log.
    /// </remarks>
    Task RecordAsync(SecurityEvent securityEvent);
}

/// <summary>What the current request says about its client. Implemented in Api.</summary>
public interface IRequestInfo
{
    /// <summary>The real client's address: through our own proxy only (forwarded headers). Null when unknown.</summary>
    IPAddress? ClientIp { get; }

    /// <summary>The User-Agent header with control characters removed and cut to 512 characters; null when none is left.</summary>
    string? UserAgent { get; }
}
