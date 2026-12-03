using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FleetCheck.Integration.Tests.OpenApi;

/// <summary>
/// backend/openapi.json is the API contract the front end generates its TypeScript types from
/// (npm run api:types). This test fails when the API and the committed document differ, so a
/// change to an endpoint or DTO cannot be merged without updating the front-end types too.
/// </summary>
public class OpenApiSnapshotTests
{
    // Set UPDATE_OPENAPI_SNAPSHOT=1 to rewrite backend/openapi.json from the running API.
    private static readonly bool _update = Environment.GetEnvironmentVariable("UPDATE_OPENAPI_SNAPSHOT") == "1";

    private static readonly JsonSerializerOptions _writeOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public async Task CommittedOpenApiDocumentMatchesTheApi()
    {
        // The document needs no database; an unreachable one keeps this test free of Docker.
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        using var client = factory.CreateClient();

        var json = await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative));
        var actual = Normalise(json);
        var snapshotPath = Path.Combine(FindBackendRoot(), "openapi.json");

        if (_update)
        {
            await File.WriteAllTextAsync(snapshotPath, actual);
            return;
        }

        var expected = File.Exists(snapshotPath) ? Normalise(await File.ReadAllTextAsync(snapshotPath)) : "";
        Assert.True(expected == actual,
            "backend/openapi.json is out of date. Run `UPDATE_OPENAPI_SNAPSHOT=1 dotnet test backend/FleetCheck.sln "
            + "--filter OpenApiSnapshotTests`, then `npm run api:types` in frontend/, and commit both files.");
    }

    // Same JSON, same text: indented, LF line endings, trailing newline.
    private static string Normalise(string json)
    {
        // Parse!: returns null only for the JSON literal "null", never for an OpenAPI document.
        return JsonNode.Parse(json)!.ToJsonString(_writeOptions).ReplaceLineEndings("\n") + "\n";
    }

    private static string FindBackendRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "FleetCheck.sln")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find FleetCheck.sln above " + AppContext.BaseDirectory);
    }
}
