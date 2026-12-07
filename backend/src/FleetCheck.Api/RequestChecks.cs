using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace FleetCheck.Api;

/// <summary>Whether the request checks refused a request, for the security log's "the request checks" reason (SPEC FR-L2).</summary>
internal static class RequestChecks
{
    /// <summary>
    /// True when a filter after the caller's stopped the action before it ran with one of the request checks'
    /// answers: 400 from <see cref="ValidationFilter"/> (a validator failed) or from [ApiController]'s automatic 400
    /// for a body that did not bind (malformed JSON, no body); or 415 from [ApiController]'s
    /// <c>UnsupportedContentTypeFilter</c>, for a content type the API does not read (none included), when the body is
    /// not read at all. Each stops the pipeline, so the outer filter sees <see cref="ActionExecutedContext.Canceled"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only these two statuses, not every 4xx: another filter that stops a request later (such as a guard that
    /// answers 403) must not be recorded as a request-check refusal by accident, so a new request check with another
    /// status is added here on purpose. No test enforces this choice; today no later filter stops a request with
    /// another 4xx.
    /// </para>
    /// <para>
    /// A 400 the action itself gives (a wrong current password, FieldInvalidException) is not one: the action ran,
    /// and the exception reaches the outer filter as <see cref="ActionExecutedContext.Exception"/>, not as a result.
    /// </para>
    /// </remarks>
    public static bool Refused(ActionExecutedContext executed) =>
        executed.Canceled
        && executed.Exception is null
        && executed.Result is IStatusCodeActionResult { StatusCode: StatusCodes.Status400BadRequest or StatusCodes.Status415UnsupportedMediaType };
}
