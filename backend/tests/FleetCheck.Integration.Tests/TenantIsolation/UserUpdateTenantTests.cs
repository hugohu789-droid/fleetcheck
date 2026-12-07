using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using FleetCheck.Integration.Tests.Users;
using Npgsql;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 3 and 7 and FR-U2 for renaming a user, with the strongest forgery there is: organisation A's
/// Org Admin, with A's real token, sends B's user's real ID and that row's real current row version, with and
/// without a forged organisation in the body. It gets exactly the 404 a made-up ID gets, B's row is unchanged, and
/// no new audit row anywhere names B's user.
/// </summary>
public sealed class UserUpdateTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    [InlineData(null)]
    [InlineData("B")]
    [InlineData("A")]
    public async Task RenamingAnotherOrganisationsUserIsNotFoundAndChangesNothing(string? forgedTenant)
    {
        var before = await StoredAsync(_data.OrgAdminB.Id);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgAdminB.Id)).Select(row => row.Id).ToList();
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var madeUp = Guid.CreateVersion7();

        using var other = await UserCalls.PutAsync(_client, token, _data.OrgAdminB.Id, Body(before.RowVersion, forgedTenant));
        using var none = await UserCalls.PutAsync(_client, token, madeUp, Body(before.RowVersion, forgedTenant));

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (other.StatusCode, none.StatusCode));
        Assert.Equal(await NormalisedAsync(none, madeUp), await NormalisedAsync(other, _data.OrgAdminB.Id));
        Assert.Equal(before, await StoredAsync(_data.OrgAdminB.Id));

        // Read straight from both audit tables, with no tenant filter: a broken load would write its row under A.
        // The only rows naming B's user are the ones from before (its creation).
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, _data.OrgAdminB.Id)).Select(row => row.Id).ToList());
    }

    /// <summary>
    /// FR-A4 with SPEC 7.1 rule 7: B's shared account, with its real ID and version, gets the 404 a made-up ID gets,
    /// not the 403 an own shared account gets, so a refusal never shows that another organisation's user exists or
    /// is shared.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("B")]
    [InlineData("A")]
    public async Task AnotherOrganisationsSharedAccountIsNotFoundNotForbidden(string? forgedTenant)
    {
        var shared = await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantB);
        var before = await StoredAsync(shared.Id);
        var audited = (await AuditRows.OfEntityAsync(postgres.ConnectionString, shared.Id)).Select(row => row.Id).ToList();
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var madeUp = Guid.CreateVersion7();

        using var other = await UserCalls.PutAsync(_client, token, shared.Id, Body(before.RowVersion, forgedTenant));
        using var none = await UserCalls.PutAsync(_client, token, madeUp, Body(before.RowVersion, forgedTenant));

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (other.StatusCode, none.StatusCode));
        Assert.Equal(await NormalisedAsync(none, madeUp), await NormalisedAsync(other, shared.Id));
        Assert.Equal(before, await StoredAsync(shared.Id));
        Assert.Equal(audited, (await AuditRows.OfEntityAsync(postgres.ConnectionString, shared.Id)).Select(row => row.Id).ToList());
    }

    [Fact]
    public async Task TheOwnUserWithTheOtherOrganisationsRowVersionIsAConflict()
    {
        var b = await StoredAsync(_data.OrgAdminB.Id);
        var a = await StoredAsync(_data.OrgUserA.Id);
        Assert.NotEqual(a.RowVersion, b.RowVersion); // Otherwise the version would be A's own, and the test would prove nothing.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.PutAsync(_client, token, _data.OrgUserA.Id, Body(b.RowVersion, forgedTenant: "B"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(a, await StoredAsync(_data.OrgUserA.Id));
        Assert.Equal(b, await StoredAsync(_data.OrgAdminB.Id));
    }

    private object Body(uint rowVersion, string? forgedTenant) => forgedTenant switch
    {
        "A" => new { displayName = "Forged By A", rowVersion, tenantId = _data.TenantA },
        "B" => new { displayName = "Forged By A", rowVersion, tenantId = _data.TenantB },
        _ => new { displayName = "Forged By A", rowVersion },
    };

    // The problem details with the trace ID and the requested ID taken out; everything else must match exactly.
    private static async Task<string> NormalisedAsync(HttpResponseMessage response, Guid id)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsObject()
            ?? throw new InvalidOperationException("No problem details in the 404.");
        Assert.True(body.Remove("traceId"), "The 404 has no trace ID.");
        var detail = body["detail"]?.GetValue<string>() ?? throw new InvalidOperationException("No detail in the 404.");
        body["detail"] = detail.Replace(id.ToString(), "{id}", StringComparison.OrdinalIgnoreCase);
        return body.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    private async Task<(string DisplayName, uint RowVersion, DateTimeOffset UpdatedAt, Guid? UpdatedBy)> StoredAsync(Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT display_name, xmin, updated_at, updated_by FROM app_user WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "No user with that ID.");
        return (reader.GetString(0), reader.GetFieldValue<uint>(1), reader.GetFieldValue<DateTimeOffset>(2), reader.IsDBNull(3) ? null : reader.GetGuid(3));
    }
}
