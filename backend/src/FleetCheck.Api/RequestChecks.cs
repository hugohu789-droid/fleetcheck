using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace FleetCheck.Api;

/// <summary>Whether the request checks refused a request, for the security log's "the request checks" reason (SPEC FR-L2).</summary>
internal static class RequestChecks
{
    /// <summary>
    /// True when a filter after the caller's stopped the action with 400 before it ran: <see cref="ValidationFilter"/>
    /// (a validator failed), or [ApiController]'s automatic 400 for a body that did not bind (malformed JSON, no
    /// body). Both stop the pipeline, so the outer filter sees <see cref="ActionExecutedContext.Canceled"/>.
    /// </summary>
    /// <remarks>
    /// A 400 the action itself gives (a wrong current password, FieldInvalidException) is not one: the action ran,
    /// and the exception reaches the outer filter as <see cref="ActionExecutedContext.Exception"/>, not as a result.
    /// </remarks>
    public static bool Refused(ActionExecutedContext executed) =>
        executed.Canceled
        && executed.Exception is null
        && executed.Result is IStatusCodeActionResult { StatusCode: StatusCodes.Status400BadRequest };
}
