using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FleetCheck.Application.Authorization;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;
using Npgsql;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 2 and 7 and FR-U2 for reading users: organisation A's Org Admin, signed in with A's real token,
/// sees only A's users and their count, and gets for B's user, by B's real ID, exactly the 404 a made-up ID gets.
/// The requests also carry a forged organisation in the query string, B's and A's own: the tenant comes only from
/// the token.
/// </summary>
public sealed class UserReadTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Theory]
    [InlineData("")]
    [InlineData("&tenantId=B")]
    public async Task TheListHoldsOnlyTheOwnUsersAndCountsOnlyThem(string forged)
    {
        // A has three users and B, after this, three more than A; so a count of every organisation, or of B's
        // alone, cannot equal A's, and a leak through `total` shows (SPEC 7.1 rule 2).
        for (var i = 0; i < 5; i++)
        {
            await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantB, $"Bee {i}", SystemRoles.OrgUser);
        }

        var a = await UserCalls.ExpectedAsync(_factory, _data.TenantA);
        var b = await UserCalls.ExpectedAsync(_factory, _data.TenantB);
        Assert.NotEqual(a.Count, b.Count);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/users?page=1&pageSize=100{Forge(forged)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await UserCalls.ReadPageAsync(response);
        Assert.Equal(a.Select(u => u.Id), page.Items.Select(u => u.Id));
        Assert.Equal(a.Count, page.Total);
        Assert.DoesNotContain(page.Items, u => b.Any(other => other.Id == u.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?tenantId=B")]
    [InlineData("?tenantId=A")]
    public async Task AnotherOrganisationsUserGetsTheSameNotFoundAsAMadeUpId(string forged)
    {
        var before = await StoredUserAsync(_data.OrgAdminB.Id);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var madeUp = Guid.CreateVersion7();

        using var other = await UserCalls.GetAsync(_client, token, $"/api/users/{_data.OrgAdminB.Id}{Forge(forged)}");
        using var none = await UserCalls.GetAsync(_client, token, $"/api/users/{madeUp}{Forge(forged)}");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (other.StatusCode, none.StatusCode));
        Assert.Equal(
            await NormalisedAsync(none, madeUp),
            await NormalisedAsync(other, _data.OrgAdminB.Id));
        Assert.DoesNotContain(_data.OrgAdminB.Email, await other.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        // A read only reads: B's row is as it was.
        Assert.Equal(before, await StoredUserAsync(_data.OrgAdminB.Id));
    }

    // "tenantId=A" and "tenantId=B" become the real IDs of this test's organisations.
    private string Forge(string forged) =>
        forged.Replace("tenantId=A", $"tenantId={_data.TenantA}", StringComparison.Ordinal)
            .Replace("tenantId=B", $"tenantId={_data.TenantB}", StringComparison.Ordinal);

    // The problem details with the two values that differ per request taken out: the trace ID, and the ID asked
    // for, which the detail names. Everything else must match exactly.
    private static async Task<string> NormalisedAsync(HttpResponseMessage response, Guid id)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsObject()
            ?? throw new InvalidOperationException("No problem details in the 404.");
        Assert.True(body.Remove("traceId"), "The 404 has no trace ID.");
        var detail = body["detail"]?.GetValue<string>() ?? throw new InvalidOperationException("No detail in the 404.");
        body["detail"] = detail.Replace(id.ToString(), "{id}", StringComparison.OrdinalIgnoreCase);
        return body.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private async Task<(string DisplayName, string Status, uint RowVersion)> StoredUserAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT display_name, status, xmin FROM app_user WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "No user with that ID.");
        return (reader.GetString(0), reader.GetString(1), reader.GetFieldValue<uint>(2));
    }
}
