using System.Text.Json;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Errors;

/// <summary>
/// docs/backend.md: typed business exceptions are mapped to problem details in one handler.
/// SPEC 7.1 rule 7: a record that is missing, or belongs to another organisation, is 404. FR-A4: what a
/// demo account may not do is 403 with the rule's message.
/// </summary>
public class ProblemExceptionHandlerTests
{
    [Fact]
    public async Task NotFoundIs404ProblemDetails()
    {
        var id = Guid.CreateVersion7();

        var (status, problem) = await HandleAsync(new NotFoundException("Vehicle", id));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        using (problem)
        {
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Contains(id.ToString(), problem.RootElement.GetProperty("detail").GetString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ADemoAccountRestrictionIs403ProblemDetailsWithTheRulesMessage()
    {
        var (status, problem) = await HandleAsync(new DemoAccountRestrictedException("A demo account cannot delete organisations or users."));

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        using (problem)
        {
            Assert.Equal(403, problem.RootElement.GetProperty("status").GetInt32());
            Assert.Equal("A demo account cannot delete organisations or users.", problem.RootElement.GetProperty("detail").GetString());
        }
    }

    private static async Task<(int Status, JsonDocument Problem)> HandleAsync(Exception exception)
    {
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();

        var handled = false;
        foreach (var handler in scope.ServiceProvider.GetServices<IExceptionHandler>())
        {
            handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
            if (handled)
            {
                break;
            }
        }

        Assert.True(handled);
        context.Response.Body.Position = 0;
        return (context.Response.StatusCode, await JsonDocument.ParseAsync(context.Response.Body));
    }
}
