using System.Text.Json;

namespace FleetCheck.Integration.Tests.OpenApi;

/// <summary>
/// docs/backend.md: every list endpoint takes <c>page</c> and <c>pageSize</c>, and docs/frontend.md has the
/// front end send those names. The front end's types are generated from the published contract, so the
/// contract must name query parameters the way the rule docs do: camelCase, as the JSON bodies are.
/// </summary>
public class QueryParameterNamesTests
{
    [Fact]
    public async Task TheUserListPublishesItsQueryParametersInCamelCase()
    {
        var parameters = QueryParameters(await ReadDocumentAsync())
            .Where(p => p.Path == "/api/users" && p.Method == "get")
            .Select(p => p.Name);

        Assert.Equal(["page", "pageSize", "search", "status", "role", "sort"], parameters);
    }

    [Fact]
    public async Task EveryQueryParameterIsCamelCase()
    {
        var notCamelCase = QueryParameters(await ReadDocumentAsync())
            .Where(p => !char.IsLower(p.Name[0]))
            .Select(p => $"{p.Method.ToUpperInvariant()} {p.Path}: {p.Name}");

        Assert.Empty(notCamelCase);
    }

    private static async Task<JsonElement> ReadDocumentAsync()
    {
        // The document needs no database; an unreachable one keeps this test free of Docker.
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        using var client = factory.CreateClient();
        var json = await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative));
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    private static IEnumerable<(string Path, string Method, string Name)> QueryParameters(JsonElement document)
    {
        foreach (var path in document.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                if (!operation.Value.TryGetProperty("parameters", out var parameters))
                {
                    continue;
                }

                foreach (var parameter in parameters.EnumerateArray())
                {
                    if (parameter.GetProperty("in").GetString() == "query")
                    {
                        yield return (path.Name, operation.Name, parameter.GetProperty("name").GetString()!);
                    }
                }
            }
        }
    }
}
