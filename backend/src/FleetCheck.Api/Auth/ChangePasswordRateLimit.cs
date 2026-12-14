using System.Threading.RateLimiting;
using FleetCheck.Application.Common;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FleetCheck.Api.Auth;

/// <summary>
/// The change-password rate limit (SPEC FR-A3): at most 5 attempts a minute per account, in fixed one-minute
/// windows, every attempt counted, successful or not, a demo account's included. A stolen access token (15
/// minutes, FR-A2) so gives at most about 80 guesses at the current password. Separate from the sign-in limit.
/// </summary>
/// <remarks>
/// The account is the signed-in one, from the access token, so only someone holding that account's token can use
/// up its attempts. The counters are in memory, like the sign-in limit's (Program.cs): right for the one API
/// replica the demo runs; a restart resets them.
/// </remarks>
public sealed class ChangePasswordRateLimiter : IDisposable
{
    public const int PerAccount = 5;
    public static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);

    /// <summary>The limit of SPEC FR-A3, in one-minute windows.</summary>
    public ChangePasswordRateLimiter(TimeProvider time) : this(OneMinute, time)
    {
    }

    /// <summary>Another window length, for tests only: the built-in limiter takes no clock.</summary>
    public ChangePasswordRateLimiter(TimeSpan window, TimeProvider? time = null)
    {
        Window = window;
        // One limiter per account, created on first use and dropped when idle. Only signed-in accounts make
        // keys, so their number is bounded by the accounts that exist.
        _limiter = PartitionedRateLimiter.Create<string, string>(account =>
            RateLimitPartition.GetFixedWindowLimiter(account, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = PerAccount,
                Window = Window,
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
        _refusals = new RateLimitRefusals(window, time ?? TimeProvider.System);
    }

    public TimeSpan Window { get; }

    private readonly PartitionedRateLimiter<string> _limiter;
    private readonly RateLimitRefusals _refusals;
    private readonly Lock _gate = new();

    /// <summary>
    /// Counts the attempt: whether it is allowed, and for a refusal, when to retry and whether it is the first of the
    /// account's window (the one the security log records, SPEC FR-L2; see <see cref="RateLimitRefusals"/>).
    /// </summary>
    /// <param name="tenantId">The account's organisation; null for a platform user (Super Admin).</param>
    public RateLimitDecision Acquire(Guid userId, Guid? tenantId)
    {
        var key = AccountKey(userId, tenantId);
        // The decision and the record of refusals together, so no other request falls between them.
        lock (_gate)
        {
            using var lease = _limiter.AttemptAcquire(key);
            if (!lease.IsAcquired)
            {
                return RateLimitDecision.Refused(lease, _refusals, "change-password:" + key);
            }

            _refusals.Granted("change-password:" + key);
            return RateLimitDecision.Allowed;
        }
    }

    /// <summary>The security log could not save this refusal's row: the window's next refusal is recorded instead.</summary>
    public void NotRecorded(RateLimitDecision refusal)
    {
        if (refusal.RefusedKey is { } key)
        {
            lock (_gate)
            {
                _refusals.NotRecorded(key);
            }
        }
    }

    public void Dispose() => _limiter.Dispose();

    // Organisation users and platform users are in different tables, so the key names the kind as well as the ID.
    private static string AccountKey(Guid userId, Guid? tenantId) => tenantId is null ? $"platform:{userId}" : $"org:{userId}";
}

/// <summary>Applies <see cref="ChangePasswordRateLimiter"/> to the change-password action; over the limit, 429 with Retry-After.</summary>
/// <remarks>
/// Also records in the security log (SPEC FR-L2) the refusals that never reach the ChangePassword use case: over the
/// rate limit (the first of the account's window), and refused by the request checks (a 400 or a 415,
/// <see cref="RequestChecks"/>). Both go to the signed-in account's own log, from its access token, as the use
/// case's refusals do.
/// </remarks>
internal sealed partial class ChangePasswordRateLimitFilter(
    ChangePasswordRateLimiter limiter,
    ISecurityLog securityLog,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant,
    IProblemDetailsService problemDetails,
    ILogger<ChangePasswordRateLimitFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // The action requires a signed-in user, and authorization runs before action filters, so there is one.
        var userId = currentUser.UserId ?? throw new InvalidOperationException("The change-password rate limit needs a signed-in user.");
        var tenantId = currentTenant.TenantId;
        var decision = limiter.Acquire(userId, tenantId);
        if (decision.IsAllowed)
        {
            var executed = await next();
            // Not a wrong current password: that 400 is thrown by the action (RequestChecks), and the use case records it.
            if (RequestChecks.Refused(executed))
            {
                await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.PasswordChangeRefused, SecurityEventReason.InvalidRequest, userId, tenantId));
            }

            return;
        }

        var retryAfter = TooManyRequests.RetryAfterSeconds(decision.RetryAfter, limiter.Window);
        LogRefused(logger, userId, retryAfter);
        if (decision.IsFirstRefusalInWindow)
        {
            try
            {
                await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.PasswordChangeRefused, SecurityEventReason.RateLimited, userId, tenantId));
            }
            catch
            {
                limiter.NotRecorded(decision);
                throw;
            }
        }

        await TooManyRequests.WriteAsync(context, problemDetails, "Too many password change attempts.", retryAfter);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password change attempt by user {UserId} refused by the rate limit; retry after {RetryAfterSeconds} s")]
    private static partial void LogRefused(ILogger logger, Guid userId, int retryAfterSeconds);
}
