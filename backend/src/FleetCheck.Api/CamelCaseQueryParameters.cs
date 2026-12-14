using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FleetCheck.Api;

/// <summary>
/// Publishes query parameters under camelCase names, as docs/backend.md and docs/frontend.md name them
/// (<c>page</c>, <c>pageSize</c>) and as the JSON bodies are. ApiExplorer names a query parameter bound from a
/// request record's property after the C# property (<c>Page</c>), and the front end's types are generated
/// from this document. Only the document changes: MVC binds query parameters case-insensitively, so
/// <c>page</c> was always accepted. The validation error keys have the same names (<see cref="PublishedErrorKeys"/>).
/// </summary>
internal sealed class CamelCaseQueryParameters : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            if (parameter is { In: ParameterLocation.Query, Name: not null })
            {
                parameter.Name = JsonNamingPolicy.CamelCase.ConvertName(parameter.Name);
            }
        }

        return Task.CompletedTask;
    }
}
