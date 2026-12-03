using System.Text.Json;
using FleetCheck.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Errors;

/// <summary>
/// docs/backend.md: typed business exceptions are mapped to problem details in one handler.
/// SPEC 7.1 rule 7: a record that is missing, or belongs to another organisation, is 404.
/// </summary>
public class ProblemExceptionHandlerTests
{
    [Fact]
    public async Task NotFoundIs404ProblemDetails()
    {
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();
        var id = Guid.CreateVersion7();

        var handled = false;
        foreach (var handler in scope.ServiceProvider.GetServices<IExceptionHandler>())
        {
            handled = await handler.TryHandleAsync(context, new NotFoundException("Vehicle", id), CancellationToken.None);
            if (handled)
            {
                break;
            }
        }

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Contains(id.ToString(), problem.RootElement.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }
}
