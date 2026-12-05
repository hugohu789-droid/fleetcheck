using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using FleetCheck.Application.Auth;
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
/// </remarks>
internal sealed class LoginRateLimiter : IDisposable
{
    public const int PerIpAndEmail = 10;
    public const int PerIp = 30;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    // One limiter per partition, created on first use; the built-in partitioned limiter drops idle ones.
    private readonly PartitionedRateLimiter<LoginAttempt> _limiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<LoginAttempt, string>(attempt =>
            FixedWindow($"{attempt.ClientIp}\n{attempt.Email}", PerIpAndEmail)),
        PartitionedRateLimiter.Create<LoginAttempt, string>(attempt => FixedWindow(attempt.ClientIp, PerIp)));

    /// <summary>Counts the attempt; the lease says whether it is allowed, and if not, when to retry.</summary>
    public RateLimitLease Acquire(IPAddress? clientIp, string? email) =>
        _limiter.AttemptAcquire(new LoginAttempt(ClientKey(clientIp), (email ?? "").Trim().ToLowerInvariant()));

    public void Dispose() => _limiter.Dispose();

    private static RateLimitPartition<string> FixedWindow(string key, int permits) =>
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

    private readonly record struct LoginAttempt(string ClientIp, string Email);
}

/// <summary>Applies <see cref="LoginRateLimiter"/> to the sign-in action; over the limit, 429 with Retry-After.</summary>
internal sealed partial class LoginRateLimitFilter(
    LoginRateLimiter limiter,
    IProblemDetailsService problemDetails,
    ILogger<LoginRateLimitFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // The email as sent; null when the body did not bind (still an attempt, counted on the IP).
        var email = context.ActionArguments.Values.OfType<LoginRequest>().FirstOrDefault()?.Email;
        using var lease = limiter.Acquire(context.HttpContext.Connection.RemoteIpAddress, email);
        if (lease.IsAcquired)
        {
            await next();
            return;
        }

        // Whole seconds until the window ends, at least one.
        var retryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
            ? Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds))
            : (int)LoginRateLimiter.Window.TotalSeconds;
        LogRefused(logger, retryAfter);
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
        // Written here, as application/problem+json: an ObjectResult would take the controller's [Produces]
        // content type instead.
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many sign-in attempts.",
                Detail = $"Try again in {retryAfter} seconds.",
            },
        });
        context.Result = new EmptyResult();
    }

    // No IP or email in the log (docs/backend.md, Logging); the security log (FR-L2) records attempts.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in attempt refused by the rate limit; retry after {RetryAfterSeconds} s")]
    private static partial void LogRefused(ILogger logger, int retryAfterSeconds);
}
