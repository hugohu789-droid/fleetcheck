using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Health;
using Npgsql;

namespace FleetCheck.Integration.Tests.Health;

public class HealthEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ReturnsVersionAndDatabaseUpWhenDatabaseIsReachable()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative));
        var health = await response.Content.ReadFromJsonAsync<HealthDto>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(health);
        Assert.Equal("ok", health.Status);
        Assert.Equal("up", health.Database);
        Assert.False(string.IsNullOrWhiteSpace(health.Version));
    }

    [Fact]
    public async Task AcceptsConnectionStringAsPostgresUrl()
    {
        // Production gets Neon's postgresql:// URL as is; the API converts it (PostgresConnectionString).
        var keywords = new NpgsqlConnectionStringBuilder(postgres.ConnectionString);
        // Username!, Password!, Database!: Testcontainers' connection string always sets all three.
        var url = $"postgresql://{Uri.EscapeDataString(keywords.Username!)}:{Uri.EscapeDataString(keywords.Password!)}"
            + $"@{keywords.Host}:{keywords.Port}/{Uri.EscapeDataString(keywords.Database!)}?sslmode=disable";
        await using var factory = new ApiFactory(url);
        using var client = factory.CreateClient();

        var health = await client.GetFromJsonAsync<HealthDto>(new Uri("/api/health", UriKind.Relative));

        Assert.NotNull(health);
        Assert.Equal("up", health.Database);
    }

    // Each value is distinctive so the leak check below cannot match by accident.
    private const string _leakHost = "leakcheck-host.invalid";
    private const string _leakDatabase = "leakcheck_db";
    private const string _leakUser = "leakcheck_user";
    private const string _leakPassword = "leakcheck-P4ssw0rd";

    public static TheoryData<string> UnusableConnectionStrings => new()
    {
        // Nothing listens on port 1, so the connection is refused straight away.
        $"Host=127.0.0.1;Port=1;Database={_leakDatabase};Username={_leakUser};Password={_leakPassword};Timeout=2",
        // The host name does not resolve (.invalid is reserved, RFC 6761).
        $"Host={_leakHost};Database={_leakDatabase};Username={_leakUser};Password={_leakPassword};Timeout=2",
        // Not a connection string at all: Npgsql cannot parse it (EF's CanConnectAsync reports false).
        $"{_leakHost};{_leakPassword}",
        // A Neon-style URL with a parameter the converter rejects: creating the context throws.
        $"postgresql://{_leakUser}:{_leakPassword}@{_leakHost}/{_leakDatabase}?sslmode=require&unknown=1",
        // Missing: creating the context throws.
        "",
    };

    [Theory]
    [MemberData(nameof(UnusableConnectionStrings))]
    public async Task ReportsDatabaseDownButStillAnswersWhenDatabaseIsUnusable(string connectionString)
    {
        await using var factory = new ApiFactory(connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/api/health", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        // Checked first, so a leaking error page fails here rather than at JSON parsing below.
        // The body is public (no sign-in): it must say only "down", never why. Exception text could
        // carry the host, the user or the password from the connection string.
        foreach (var leak in new[] { _leakHost, _leakDatabase, _leakUser, _leakPassword, "127.0.0.1", "Exception", "Npgsql", "   at " })
        {
            Assert.DoesNotContain(leak, body, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var health = JsonSerializer.Deserialize<HealthDto>(body, JsonSerializerOptions.Web);
        Assert.NotNull(health);
        Assert.Equal("degraded", health.Status);
        Assert.Equal("down", health.Database);
    }
}
