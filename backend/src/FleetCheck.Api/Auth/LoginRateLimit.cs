using System.Net;
using System.Threading.RateLimiting;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FleetCheck.Api.Auth;

/// <summary>
/// The sign-in rate limit (SPEC FR-A1): at most 10 attempts a minute per client IP and email, and 30 a minute
/// per client IP, in fixed one-minute windows. Every attempt counts, successful or not, and there is no limit
/// per email alone: the demo accounts' emails are public, so such a limit would let anyone lock them out.
/// </summary>
/// <remarks>
/// The limiters are .NET's built-in fixed-window rate limiters (System.Threading.RateLimiting). They are
/// applied by an action filter, not by ASP.NET Core's rate-limiting middleware, because the email is in the
/// request body: the middleware picks a partition before the body is read and cannot await it. The filter
/// runs before every other action filter, the validation filter included, so a refused or invalid request
/// still counts. The client IP is the one the forwarded-headers middleware settled on (ForwardedHeadersSetup).
/// The two limits are taken in turn under one lock, with the record of refusals (<see cref="RateLimitRefusals"/>),
/// so the security log knows which key refused and records it once per window (SPEC FR-L2).
/// </remarks>
public sealed class LoginRateLimiter : IDisposable
{
    public const int PerIpAndEmail = 10;
    public const int PerIp = 30;
    public static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);

    /// <summary>The limits of SPEC FR-A1, in one-minute windows.</summary>
    public LoginRateLimiter(TimeProvider time) : this(OneMinute, time)
    {
    }

    /// <summary>Another window length, for tests only: the built-in limiter takes no clock, so a test that
    /// shows a window ending uses a short one.</summary>
    public LoginRateLimiter(TimeSpan window, TimeProvider? time = null)
    {
        Window = window;
        // One limiter per partition, created on first use; the built-in partitioned limiter drops idle ones.
        _perIp = PartitionedRateLimiter.Create<string, string>(ip => FixedWindow(ip, PerIp));
        _perIpAndEmail = PartitionedRateLimiter.Create<string, string>(key => FixedWindow(key, PerIpAndEmail));
        _refusals = new RateLimitRefusals(window, time ?? TimeProvider.System);
    }

    public TimeSpan Window { get; }

    private readonly PartitionedRateLimiter<string> _perIp;
    private readonly PartitionedRateLimiter<string> _perIpAndEmail;
    private readonly RateLimitRefusals _refusals;
    private readonly Lock _gate = new();

    /// <summary>Counts the attempt: whether it is allowed, and for a refusal, when to retry and whether it is the first of its key's window.</summary>
    public RateLimitDecision Acquire(IPAddress? clientIp, string? email)
    {
        var ip = ClientKey(clientIp);
        var ipAndEmail = $"{ip}\n{EmailKey(email)}";

        // In-memory work only, so one lock for every sign-in costs nothing that matters.
        lock (_gate)
        {
            // The IP limit first, stopping at its refusal: an IP over its 30 creates no more IP-and-email
            // partitions. Each IP thus makes at most 30 of them a minute, and each key is at most an IP plus a
            // 254-character email, so a flood of made-up emails cannot fill the memory. (A permit of the IP limit
            // is counted even when the IP-and-email limit then refuses, as the chained limiter did.)
            using (var lease = _perIp.AttemptAcquire(ip))
            {
                if (!lease.IsAcquired)
                {
                    return RateLimitDecision.Refused(lease, _refusals, "login-ip:" + ip);
                }

                _refusals.Granted("login-ip:" + ip);
            }

            using (var lease = _perIpAndEmail.AttemptAcquire(ipAndEmail))
            {
                if (!lease.IsAcquired)
                {
                    return RateLimitDecision.Refused(lease, _refusals, "login-ip-email:" + ipAndEmail);
                }

                _refusals.Granted("login-ip-email:" + ipAndEmail);
            }
        }

        return RateLimitDecision.Allowed;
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

    public void Dispose()
    {
        _perIp.Dispose();
        _perIpAndEmail.Dispose();
    }

    private RateLimitPartition<string> FixedWindow(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = Window,
            QueueLimit = 0,
            AutoReplenishment = true,
        });

    // Kestrel may report an IPv4 client mapped to IPv6; both forms are the same client.
    private static string ClientKey(IPAddress? ip) =>
        ip is null ? "unknown" : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();

    // Compared without case or surrounding spaces. An email longer than any valid one cannot be an account's,
    // so all such emails share one key: a key never holds more than a valid email.
    private static string EmailKey(string? email)
    {
        var trimmed = (email ?? "").Trim();
        return trimmed.Length > LoginRequest.EmailMaxLength ? "\ntoo-long" : trimmed.ToLowerInvariant();
    }
}

/// <summary>Applies <see cref="LoginRateLimiter"/> to the sign-in action; over the limit, 429 with Retry-After.</summary>
/// <remarks>
/// Also records in the security log (SPEC FR-L2) the sign-in refusals that never reach the Login use case: over the
/// rate limit (the first of each key's window), and refused by the request checks (a 400 or a 415,
/// <see cref="RequestChecks"/>). Both go to <c>platform_security_log</c> with no user: no account is known yet.
/// </remarks>
internal sealed partial class LoginRateLimitFilter(
    LoginRateLimiter limiter,
    ISecurityLog securityLog,
    IProblemDetailsService problemDetails,
    ILogger<LoginRateLimitFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // The email as sent; null when the body did not bind or was not read (a 415). Still an attempt, counted on the
        // IP and on the IP's empty-email key.
        var email = context.ActionArguments.Values.OfType<LoginRequest>().FirstOrDefault()?.Email;
        var decision = limiter.Acquire(context.HttpContext.Connection.RemoteIpAddress, email);
        if (decision.IsAllowed)
        {
            var executed = await next();
            if (RequestChecks.Refused(executed))
            {
                await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.SignInRefused, SecurityEventReason.InvalidRequest, UserId: null, TenantId: null));
            }

            return;
        }

        var retryAfter = TooManyRequests.RetryAfterSeconds(decision.RetryAfter, limiter.Window);
        LogRefused(logger, retryAfter);
        if (decision.IsFirstRefusalInWindow)
        {
            try
            {
                await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.SignInRefused, SecurityEventReason.RateLimited, UserId: null, TenantId: null));
            }
            catch
            {
                limiter.NotRecorded(decision);
                throw;
            }
        }

        await TooManyRequests.WriteAsync(context, problemDetails, "Too many sign-in attempts.", retryAfter);
    }

    // No IP or email in the log (docs/backend.md, Logging).
    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in attempt refused by the rate limit; retry after {RetryAfterSeconds} s")]
    private static partial void LogRefused(ILogger logger, int retryAfterSeconds);
}
