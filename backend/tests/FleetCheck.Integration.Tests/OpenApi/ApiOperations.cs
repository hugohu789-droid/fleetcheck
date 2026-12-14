using System.Text.Json;
using System.Text.Json.Nodes;

namespace FleetCheck.Integration.Tests.OpenApi;

/// <summary>One operation of the API description, with the request fields a test can fill in.</summary>
/// <param name="Method">The HTTP method, upper case.</param>
/// <param name="Path">The route template, such as <c>/api/users/{id}</c>.</param>
/// <param name="QueryParameters">The published names of its query parameters.</param>
/// <param name="BodyFields">The published paths of its JSON body's scalar fields, such as <c>email</c> or <c>address.city</c>.</param>
/// <param name="HasJsonBody">Whether it takes a JSON body.</param>
internal sealed record ApiOperation(string Method, string Path, IReadOnlyList<string> QueryParameters, IReadOnlyList<string> BodyFields, bool HasJsonBody)
{
    public override string ToString() => $"{Method} {Path}";
}

/// <summary>
/// The operations of the API's own description (<c>/openapi/v1.json</c>), read from a running API, so a test over
/// "every endpoint" covers the endpoints added later without being changed.
/// </summary>
internal static class ApiOperations
{
    // An unreachable database: the description needs none.
    private const string _noDatabase = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    public static async Task<JsonElement> ReadDocumentAsync()
    {
        await using var factory = new ApiFactory(_noDatabase);
        using var client = factory.CreateClient();
        var json = await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative));
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    public static async Task<IReadOnlyList<ApiOperation>> ReadAsync()
    {
        var document = await ReadDocumentAsync();
        var schemas = document.GetProperty("components").GetProperty("schemas");
        var operations = new List<ApiOperation>();
        foreach (var path in document.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                var query = new List<string>();
                if (operation.Value.TryGetProperty("parameters", out var parameters))
                {
                    query.AddRange(parameters.EnumerateArray()
                        .Where(p => p.GetProperty("in").GetString() == "query")
                        .Select(p => p.GetProperty("name").GetString()!)); // OpenAPI requires a parameter's name.
                }

                var fields = new List<string>();
                var hasBody = operation.Value.TryGetProperty("requestBody", out var body)
                    && body.GetProperty("content").TryGetProperty("application/json", out var content);
                if (hasBody)
                {
                    Walk(Schema(body.GetProperty("content").GetProperty("application/json").GetProperty("schema"), schemas), schemas, "", fields, depth: 0);
                }

                operations.Add(new ApiOperation(operation.Name.ToUpperInvariant(), path.Name, query, fields, hasBody));
            }
        }

        return operations;
    }

    /// <summary>A JSON body with every field absent except <paramref name="field"/>, set to <paramref name="value"/>.</summary>
    public static string BodyWith(string field, JsonNode? value)
    {
        var root = new JsonObject();
        JsonNode parent = root;
        var segments = field.Split('.');
        for (var i = 0; i < segments.Length; i++)
        {
            var (name, isArray) = segments[i].EndsWith("[0]", StringComparison.Ordinal) ? (segments[i][..^3], true) : (segments[i], false);
            var last = i == segments.Length - 1;
            JsonNode child = last && !isArray ? null! : new JsonObject();
            if (isArray)
            {
                var array = new JsonArray(last ? value?.DeepClone() : child);
                ((JsonObject)parent)[name] = array;
            }
            else
            {
                ((JsonObject)parent)[name] = last ? value?.DeepClone() : child;
            }

            parent = child;
        }

        return root.ToJsonString();
    }

    // The schema itself: behind its $ref, or for an object that may be null, the one of "null or this" that is not null.
    private static JsonElement Schema(JsonElement schema, JsonElement schemas)
    {
        if (schema.TryGetProperty("oneOf", out var either))
        {
            var given = either.EnumerateArray().Where(s => !(s.TryGetProperty("type", out var type) && type.ValueEquals("null"))).ToList();
            return given.Count == 1 ? Schema(given[0], schemas) : schema;
        }

        return schema.TryGetProperty("$ref", out var reference)
            ? schemas.GetProperty(reference.GetString()!["#/components/schemas/".Length..]) // A $ref is always a string.
            : schema;
    }

    // Collects the paths of the scalar fields: properties of objects, at any depth, and array items (as [0]).
    private static void Walk(JsonElement schema, JsonElement schemas, string prefix, List<string> fields, int depth)
    {
        if (depth > 10)
        {
            return; // A schema that refers to itself: deep enough for any test.
        }

        if (schema.TryGetProperty("allOf", out var allOf))
        {
            foreach (var part in allOf.EnumerateArray())
            {
                Walk(Schema(part, schemas), schemas, prefix, fields, depth + 1);
            }
        }

        if (schema.TryGetProperty("properties", out var properties))
        {
            foreach (var property in properties.EnumerateObject())
            {
                var path = prefix.Length == 0 ? property.Name : $"{prefix}.{property.Name}";
                var child = Schema(property.Value, schemas);
                if (child.TryGetProperty("properties", out _) || child.TryGetProperty("allOf", out _))
                {
                    Walk(child, schemas, path, fields, depth + 1);
                }
                else if (child.TryGetProperty("items", out var items))
                {
                    var item = Schema(items, schemas);
                    if (item.TryGetProperty("properties", out _) || item.TryGetProperty("allOf", out _))
                    {
                        Walk(item, schemas, path + "[0]", fields, depth + 1);
                    }
                    else
                    {
                        fields.Add(path + "[0]");
                    }
                }
                else
                {
                    fields.Add(path);
                }
            }
        }
    }
}
