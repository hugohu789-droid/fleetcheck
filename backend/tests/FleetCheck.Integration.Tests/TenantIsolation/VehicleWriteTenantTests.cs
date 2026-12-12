using System.Net;
using System.Text.Json.Nodes;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 3 and 7 for the vehicle writes (specs/vehicles.md, Demo v1, part 2, criterion 2): organisation
/// A's Org Admin (for records and readings also its Org User), with A's real token, gets for B's vehicle, by its real ID and real row version, exactly the 404 a
/// made-up ID gets on edit, status, record and reading, and B's vehicle is unchanged. A new vehicle is always A's,
/// whatever organisation the request names, and a plate only has to be unique within the organisation.
/// </summary>
public sealed class VehicleWriteTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    [InlineData("PUT", "", false)]
    [InlineData("POST", "/status", false)]
    [InlineData("POST", "/records", false)]
    [InlineData("POST", "/odometer-readings", false)]
    // Without vehicle:write, the vehicle is still looked up first: 404, not the 403 of one not assigned to them.
    [InlineData("POST", "/records", true)]
    [InlineData("POST", "/odometer-readings", true)]
    public async Task AnotherOrganisationsVehicleIs404LikeAMadeUpOneAndStaysUnchanged(string method, string suffix, bool asOrgUser)
    {
        var b = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "BEE1");
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantB, b);
        var token = await AuthTestData.SignInAsync(_client, asOrgUser ? _data.OrgUserA : _data.OrgAdminA);

        // B's real ID with B's real row version, and a forged organisation in the query and the body.
        var body = VehicleWriteTests.ValidBody(suffix, before.RowVersion);
        body["tenantId"] = _data.TenantB.ToString();
        using var real = await VehicleTestData.SendAsync(
            _client, token, new HttpMethod(method), $"/api/vehicles/{b}{suffix}?tenantId={_data.TenantB}", body);
        using var madeUp = await VehicleTestData.SendAsync(
            _client, token, new HttpMethod(method), $"/api/vehicles/{Guid.CreateVersion7()}{suffix}", VehicleWriteTests.ValidBody(suffix, before.RowVersion));

        Assert.Equal(HttpStatusCode.NotFound, real.StatusCode);
        Assert.Equal(madeUp.StatusCode, real.StatusCode);
        var problem = await UserCalls.ReadJsonAsync(real);
        Assert.Equal((await UserCalls.ReadJsonAsync(madeUp)).GetProperty("title").GetString(), problem.GetProperty("title").GetString());

        var after = await VehicleTestData.LoadAsync(_factory, _data.TenantB, b);
        Assert.Equal(
            (before.RowVersion, before.Vehicle.Plate, before.Vehicle.OperationalStatus, 0, 0),
            (after.RowVersion, after.Vehicle.Plate, after.Vehicle.OperationalStatus, after.Records, after.Readings));
    }

    [Fact]
    public async Task ANewVehicleIsTheTokensOrganisationsWhateverTheRequestNames()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        var body = VehicleTestData.VehicleBody("MINE1");
        body["tenantId"] = _data.TenantB.ToString();

        using var response = await VehicleTestData.SendAsync(_client, token, HttpMethod.Post, $"/api/vehicles?tenantId={_data.TenantB}", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await VehicleTestData.ReadVehicleAsync(response)).Id;
        Assert.Equal("MINE1", (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Vehicle.Plate);

        var tokenB = await AuthTestData.SignInAsync(_client, _data.OrgAdminB);
        using var fromB = await UserCalls.GetAsync(_client, tokenB, $"/api/vehicles/{id}");
        Assert.Equal(HttpStatusCode.NotFound, fromB.StatusCode);
    }

    [Fact]
    public async Task APlateUsedInAnotherOrganisationIsFree()
    {
        var b = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "SHARED1");
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var created = await VehicleTestData.SendAsync(_client, token, HttpMethod.Post, "/api/vehicles", VehicleTestData.VehicleBody("shared1"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        // And an edit to it: A's other vehicle may take a plate B uses.
        var a = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "OTHER1");
        var version = (await VehicleTestData.LoadAsync(_factory, _data.TenantA, a)).RowVersion;
        using var renamed = await VehicleTestData.SendAsync(
            _client, token, HttpMethod.Put, $"/api/vehicles/{a}", VehicleTestData.VehicleBody("SHARED2", version));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("SHARED1", (await VehicleTestData.LoadAsync(_factory, _data.TenantB, b)).Vehicle.Plate);
    }
}
