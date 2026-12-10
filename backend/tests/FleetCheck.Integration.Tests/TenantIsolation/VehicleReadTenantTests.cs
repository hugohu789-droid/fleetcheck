using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 2 and 7 for reading vehicles (specs/vehicles.md, Demo v1, part 1, criterion 1): organisation A's
/// Org Admin, with A's real token, sees only A's vehicles and their count, and gets for B's vehicle, by its real ID,
/// exactly the 404 a made-up ID gets. The requests also carry a forged organisation: the tenant comes only from the token.
/// </summary>
public sealed class VehicleReadTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task TheListHoldsOnlyTheOwnVehiclesAndCountsOnlyThem(string forged)
    {
        // The same plate in both organisations (allowed), and more vehicles in B, so a leak through the items or
        // through `total` shows.
        var a = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "SAME1");
        foreach (var plate in new[] { "SAME1", "BEE2", "BEE3" })
        {
            await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, plate);
        }

        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/vehicles?pageSize=100&search=e{Forge(forged)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await VehicleTestData.ReadPageAsync(response);
        Assert.Equal([a], page.Items.Select(v => v.Id));
        Assert.Equal(1, page.Total);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?tenantId=B")]
    [InlineData("?tenantId=A")]
    public async Task AnotherOrganisationsVehicleGetsTheSameNotFoundAsAMadeUpId(string forged)
    {
        var b = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "BEE1");
        await VehicleTestData.AddRecordAsync(
            _factory, _data.TenantB, new ComplianceRecord(b, ObligationCode.Rego, new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1), null, "SECRET-1", null));
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var madeUp = Guid.CreateVersion7();

        using var other = await UserCalls.GetAsync(_client, token, $"/api/vehicles/{b}{Forge(forged)}");
        using var none = await UserCalls.GetAsync(_client, token, $"/api/vehicles/{madeUp}{Forge(forged)}");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (other.StatusCode, none.StatusCode));
        Assert.Equal(await NormalisedAsync(none, madeUp), await NormalisedAsync(other, b));
        var body = await other.Content.ReadAsStringAsync();
        Assert.DoesNotContain("BEE1", body, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-1", body, StringComparison.Ordinal);
    }

    private string Forge(string forged) =>
        forged.Replace("tenantId=A", $"tenantId={_data.TenantA}", StringComparison.Ordinal)
            .Replace("tenantId=B", $"tenantId={_data.TenantB}", StringComparison.Ordinal);

    // The problem details without the trace ID, and with the ID asked for taken out of the detail (as UserReadTenantTests).
    private static async Task<string> NormalisedAsync(HttpResponseMessage response, Guid id)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())?.AsObject()
            ?? throw new InvalidOperationException("No problem details in the 404.");
        Assert.True(body.Remove("traceId"), "The 404 has no trace ID.");
        var detail = body["detail"]?.GetValue<string>() ?? throw new InvalidOperationException("No detail in the 404.");
        body["detail"] = detail.Replace(id.ToString(), "{id}", StringComparison.OrdinalIgnoreCase);
        return body.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }
}
