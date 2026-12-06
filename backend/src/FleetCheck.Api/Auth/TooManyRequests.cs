using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FleetCheck.Api.Auth;

/// <summary>The 429 answer of the rate-limit filters: problem details and a Retry-After header.</summary>
internal static class TooManyRequests
{
    /// <summary>The seconds to put in Retry-After for a refused lease of a fixed-window limiter.</summary>
    /// <remarks>
    /// The built-in fixed-window limiter gives a refused lease the window length, not the time left in the
    /// window; the same is used if it gives none. The SPEC asks only for the header.
    /// </remarks>
    public static int RetryAfterSeconds(RateLimitLease lease, TimeSpan window) =>
        RetryAfterSeconds(lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : null, window);

    /// <summary>As above, from what the limiter said to wait, if it said.</summary>
    public static int RetryAfterSeconds(TimeSpan? wait, TimeSpan window) =>
        wait is { } given ? Math.Max(1, (int)Math.Ceiling(given.TotalSeconds)) : (int)Math.Ceiling(window.TotalSeconds);

    /// <summary>Writes the 429 and ends the action, so nothing after the filter runs.</summary>
    public static async Task WriteAsync(ActionExecutingContext context, IProblemDetailsService problemDetails, string title, int retryAfter)
    {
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
                Title = title,
                Detail = $"Try again in {retryAfter} seconds.",
            },
        });
        context.Result = new EmptyResult();
    }
}
