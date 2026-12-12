using System.Net;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Logs;

/// <summary>
/// A log entity (SPEC FR-L6, docs/database.md): rows are added, never changed or deleted by application code.
/// Infrastructure refuses a save that changes or deletes one, and the database refuses an UPDATE.
/// </summary>
public interface ILogEntry;

/// <summary>What happened (SPEC FR-L2). Stored as its name.</summary>
public enum SecurityEventType
{
    SignInSucceeded,
    SignInRefused,
    SignedOut,
    PasswordChanged,
    PasswordChangeRefused,
}

/// <summary>Why a request was refused (SPEC FR-L2): a code from a fixed list, never text from the request. Stored as its name.</summary>
public enum SecurityEventReason
{
    /// <summary>The request checks (validation) refused it.</summary>
    InvalidRequest,

    /// <summary>Sign-in: no account has that email.</summary>
    NoAccount,

    /// <summary>Sign-in: the email is found among both organisation users and platform users.</summary>
    AmbiguousEmail,

    /// <summary>Sign-in: the password is wrong, whatever the account's status.</summary>
    WrongPassword,

    /// <summary>Sign-in: the right password, but the account is not active.</summary>
    InactiveAccount,

    /// <summary>Sign-in: the password was changed after it was checked and before the session was issued (FR-A3).</summary>
    PasswordChangedDuringSignIn,

    /// <summary>Sign-in: the right password, but the organisation is suspended or cancelled (FR-A1, FR-T1).</summary>
    OrganisationInactive,

    /// <summary>Over the rate limit (FR-A1, FR-A3).</summary>
    RateLimited,

    /// <summary>Password change: the signed-in account is not found.</summary>
    AccountNotFound,

    /// <summary>Password change: a demo account (FR-A4).</summary>
    DemoAccount,

    /// <summary>Password change: the current password is wrong.</summary>
    WrongCurrentPassword,
}

/// <summary>Which reasons each event may have (SPEC FR-L2). The tables' check constraints say the same.</summary>
public static class SecurityEventReasons
{
    /// <summary>The longest user agent kept (SPEC FR-L2: cut to 512 characters).</summary>
    public const int UserAgentMaxLength = 512;

    private static readonly Dictionary<SecurityEventType, IReadOnlyList<SecurityEventReason>> _allowed =
        new Dictionary<SecurityEventType, IReadOnlyList<SecurityEventReason>>
        {
            [SecurityEventType.SignInRefused] =
            [
                SecurityEventReason.InvalidRequest, SecurityEventReason.NoAccount, SecurityEventReason.AmbiguousEmail,
                SecurityEventReason.WrongPassword, SecurityEventReason.InactiveAccount,
                SecurityEventReason.PasswordChangedDuringSignIn, SecurityEventReason.OrganisationInactive,
                SecurityEventReason.RateLimited,
            ],
            [SecurityEventType.PasswordChangeRefused] =
            [
                SecurityEventReason.InvalidRequest, SecurityEventReason.AccountNotFound, SecurityEventReason.DemoAccount,
                SecurityEventReason.WrongCurrentPassword, SecurityEventReason.RateLimited,
            ],
        };

    /// <summary>The reasons a refusal event may have; empty for an event that is not a refusal, which has no reason.</summary>
    public static IReadOnlyList<SecurityEventReason> For(SecurityEventType type) =>
        _allowed.TryGetValue(type, out var reasons) ? reasons : [];

    /// <summary>A refusal has one of its own reasons; any other event has none.</summary>
    public static bool AreValid(SecurityEventType type, SecurityEventReason? reason) =>
        reason is null ? For(type).Count == 0 : For(type).Contains(reason.Value);
}

/// <summary>
/// One security event (SPEC FR-L2): when, what, why, who (by ID), from which client address and user agent. No
/// password, token, hash or email is ever stored.
/// </summary>
/// <remarks>
/// The user is kept by ID with no foreign key (docs/database.md, the user on a log row): a refused request can
/// name an account that has no row, and a log keeps the ID as it was.
/// </remarks>
public abstract class SecurityLogEntryBase : Entity, ILogEntry
{
    protected SecurityLogEntryBase(DateTimeOffset occurredAt, SecurityEventType type, SecurityEventReason? reason, IPAddress? clientIp, string? userAgent)
    {
        if (!SecurityEventReasons.AreValid(type, reason))
        {
            throw new ArgumentException($"{type} cannot have the reason {reason?.ToString() ?? "none"}.", nameof(reason));
        }

        if (userAgent is not null && (userAgent.Length == 0 || userAgent.Length > SecurityEventReasons.UserAgentMaxLength))
        {
            throw new ArgumentException($"A user agent is 1 to {SecurityEventReasons.UserAgentMaxLength} characters, or none.", nameof(userAgent));
        }

        OccurredAt = occurredAt;
        Event = type;
        Reason = reason;
        ClientIp = clientIp;
        UserAgent = userAgent;
    }

    // For EF Core, which sets the stored values.
    protected SecurityLogEntryBase()
    {
    }

    public DateTimeOffset OccurredAt { get; private set; }

    public SecurityEventType Event { get; private set; }

    public SecurityEventReason? Reason { get; private set; }

    public IPAddress? ClientIp { get; private set; }

    public string? UserAgent { get; private set; }
}

/// <summary>An event of an organisation user (<c>security_log</c>, tenant-owned).</summary>
public sealed class SecurityLogEntry : SecurityLogEntryBase, ITenantOwned
{
    public SecurityLogEntry(Guid? appUserId, DateTimeOffset occurredAt, SecurityEventType type, SecurityEventReason? reason, IPAddress? clientIp, string? userAgent)
        : base(occurredAt, type, reason, clientIp, userAgent)
    {
        AppUserId = appUserId;
    }

    // For EF Core, which sets the stored values.
    private SecurityLogEntry()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid? AppUserId { get; private set; }
}

/// <summary>
/// An event with no organisation (<c>platform_security_log</c>): a platform user's, or a sign-in refusal that comes
/// before an account is known or matches no single account (SPEC FR-L2).
/// </summary>
public sealed class PlatformSecurityLogEntry : SecurityLogEntryBase
{
    public PlatformSecurityLogEntry(Guid? platformUserId, DateTimeOffset occurredAt, SecurityEventType type, SecurityEventReason? reason, IPAddress? clientIp, string? userAgent)
        : base(occurredAt, type, reason, clientIp, userAgent)
    {
        PlatformUserId = platformUserId;
    }

    // For EF Core, which sets the stored values.
    private PlatformSecurityLogEntry()
    {
    }

    public Guid? PlatformUserId { get; private set; }
}
