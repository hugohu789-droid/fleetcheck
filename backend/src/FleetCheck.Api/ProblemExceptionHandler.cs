using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api;

/// <summary>
/// Maps typed business exceptions to problem details with their status code, in one place
/// (docs/backend.md). Any other exception is left to the default handler: 500, logged, no details.
/// </summary>
internal sealed class ProblemExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            // SPEC 7.1 rule 7: the same 404 for a missing record and another organisation's record.
            DemoModeOffException => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not found",
            },
            NotFoundException notFound => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not found",
                Detail = notFound.Message,
            },

            // One message whatever went wrong (unknown email, wrong password, disabled account), so the
            // response does not say which (Application/Auth/AuthenticationFailedException).
            AuthenticationFailedException failed => new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = failed.Message,
            },
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
