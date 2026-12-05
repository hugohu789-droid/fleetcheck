using System.Threading.RateLimiting;
using FleetCheck.Application.Common;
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
    public ChangePasswordRateLimiter() : this(OneMinute)
    {
    }

    /// <summary>Another window length, for tests only: the built-in limiter takes no clock.</summary>
    public ChangePasswordRateLimiter(TimeSpan window)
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
    }

    public TimeSpan Window { get; }

    private readonly PartitionedRateLimiter<string> _limiter;

    /// <summary>Counts the attempt; the lease says whether it is allowed, and if not, when to retry.</summary>
    /// <param name="tenantId">The account's organisation; null for a platform user (Super Admin).</param>
    public RateLimitLease Acquire(Guid userId, Guid? tenantId) => _limiter.AttemptAcquire(AccountKey(userId, tenantId));

    public void Dispose() => _limiter.Dispose();

    // Organisation users and platform users are in different tables, so the key names the kind as well as the ID.
    private static string AccountKey(Guid userId, Guid? tenantId) => tenantId is null ? $"platform:{userId}" : $"org:{userId}";
}

/// <summary>Applies <see cref="ChangePasswordRateLimiter"/> to the change-password action; over the limit, 429 with Retry-After.</summary>
internal sealed partial class ChangePasswordRateLimitFilter(
    ChangePasswordRateLimiter limiter,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant,
    IProblemDetailsService problemDetails,
    ILogger<ChangePasswordRateLimitFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // The action requires a signed-in user, and authorization runs before action filters, so there is one.
        var userId = currentUser.UserId ?? throw new InvalidOperationException("The change-password rate limit needs a signed-in user.");
        using var lease = limiter.Acquire(userId, currentTenant.TenantId);
        if (lease.IsAcquired)
        {
            await next();
            return;
        }

        var retryAfter = TooManyRequests.RetryAfterSeconds(lease, limiter.Window);
        LogRefused(logger, userId, retryAfter);
        await TooManyRequests.WriteAsync(context, problemDetails, "Too many password change attempts.", retryAfter);
    }

    // A refused attempt never reaches the ChangePassword use case; the security log task (FR-L2) records it here
    // (docs/iterations.md, Noted for later).
    [LoggerMessage(Level = LogLevel.Warning, Message = "Password change attempt by user {UserId} refused by the rate limit; retry after {RetryAfterSeconds} s")]
    private static partial void LogRefused(ILogger logger, Guid userId, int retryAfterSeconds);
}
