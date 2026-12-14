using System.Net;
using System.Text.Json;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1, 3 and 7 for drivers and assignments (specs/vehicles.md, "Drivers and assignments", criterion 7):
/// organisation A's Org Admin, with A's real token, gets for B's driver, vehicle, user or assignment, by its real ID and
/// row version, what a made-up ID gets, and B's data is unchanged.
/// </summary>
public sealed class DriverTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _a = null!; // As above.
    private DriverCalls _b = null!; // As above.
    private Guid _vehicleB;
    private DriverDetailResponse _driverB = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _a = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA));
        _b = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminB));
        _vehicleB = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, "BEE1");
        var driver = await _b.LinkAsync(await _b.AddAsync("Bee driver"), _data.OrgAdminB.Id);
        await _b.AssignAsync(_vehicleB, driver.Id);
        _driverB = await _b.DriverAsync(driver.Id);
        _driverB = await _b.ReadAsync<DriverDetailResponse>(
            $"/api/drivers/{driver.Id}/licence", HttpMethod.Put, new { expiresOn = DriverCalls.Today(_factory).AddDays(-1), rowVersion = _driverB.RowVersion });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Theory]
    [InlineData("GET", "/api/drivers/{driver}")]
    [InlineData("PUT", "/api/drivers/{driver}")]
    [InlineData("PUT", "/api/drivers/{driver}/user")]
    [InlineData("PUT", "/api/drivers/{driver}/licence")]
    [InlineData("POST", "/api/drivers/{driver}/archive")]
    [InlineData("POST", "/api/drivers/{driver}/restore")]
    [InlineData("GET", "/api/vehicles/{vehicle}/assignments")]
    [InlineData("POST", "/api/vehicle-assignments/{assignment}/end")]
    [InlineData("POST", "/api/vehicle-assignments/{assignment}/return")]
    public async Task AnotherOrganisationsRecordIs404LikeAMadeUpOneAndStaysUnchanged(string method, string path)
    {
        // One body for every write: each request takes its own fields. The organisation in it and in the query is ignored.
        var body = method == "GET" ? null : new { name = "Stolen", userId = (Guid?)null, expiresOn = "2040-01-01", rowVersion = _driverB.RowVersion, tenantId = _data.TenantB };
        var realPath = path
            .Replace("{driver}", _driverB.Id.ToString(), StringComparison.Ordinal)
            .Replace("{vehicle}", _vehicleB.ToString(), StringComparison.Ordinal)
            .Replace("{assignment}", _driverB.Assignments.Single().Id.ToString(), StringComparison.Ordinal);
        var madeUpPath = System.Text.RegularExpressions.Regex.Replace(path, "{.*}", Guid.CreateVersion7().ToString());

        using var real = await _a.SendAsync(new HttpMethod(method), $"{realPath}?tenantId={_data.TenantB}", body);
        using var madeUp = await _a.SendAsync(new HttpMethod(method), madeUpPath, body);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (real.StatusCode, madeUp.StatusCode));
        Assert.Equal((await UserCalls.ReadJsonAsync(madeUp)).GetProperty("title").GetString(), (await UserCalls.ReadJsonAsync(real)).GetProperty("title").GetString());
        await AssertBUnchangedAsync();
    }

    [Fact]
    public async Task AnotherOrganisationsVehicleOrDriverCannotBeAssigned()
    {
        var vehicleA = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "AYE1");
        var driverA = await _a.AddAsync("Aye driver");

        Assert.Equal(HttpStatusCode.NotFound, await _a.StatusAsync(HttpMethod.Post, "/api/vehicle-assignments", new { vehicleId = _vehicleB, driverId = driverA.Id }));
        Assert.Equal(HttpStatusCode.NotFound, await _a.StatusAsync(HttpMethod.Post, "/api/vehicle-assignments", new { vehicleId = vehicleA, driverId = _driverB.Id }));

        Assert.Equal(0, await DriverCalls.OpenAssignmentsAsync(_factory, _data.TenantA));
        await AssertBUnchangedAsync();
    }

    [Fact]
    public async Task AnotherOrganisationsUserCannotBeLinkedAndIsAnsweredAsAMadeUpOne()
    {
        var driver = await _a.AddAsync("Aye driver");
        var answers = new List<string>();
        foreach (var userId in new[] { _data.OrgAdminB.Id, Guid.CreateVersion7() })
        {
            using var response = await _a.SendAsync(HttpMethod.Put, $"/api/drivers/{driver.Id}/user", new { userId, rowVersion = driver.RowVersion });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            answers.Add((await UserCalls.ReadJsonAsync(response)).GetProperty("errors").GetRawText());
        }

        Assert.Equal(answers[1], answers[0]);
        Assert.Contains("userId", answers[0], StringComparison.Ordinal);
        Assert.Null((await _a.DriverAsync(driver.Id)).User);
    }

    [Fact]
    public async Task TheListsNameOnlyTheOwnOrganisationsDriversAndANewOneIsTheTokens()
    {
        var mine = await _a.ReadAsync<DriverDetailResponse>(
            $"/api/drivers?tenantId={_data.TenantB}", HttpMethod.Post, new { name = "Bee driver", tenantId = _data.TenantB });
        await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "AYE1");

        var drivers = await _a.ReadAsync<PagedResponse<DriverResponse>>($"/api/drivers?search=Bee&tenantId={_data.TenantB}");
        var vehicles = await _a.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles");

        Assert.Equal((1, mine.Id), (drivers.Total, drivers.Items.Single().Id));
        Assert.Empty(vehicles.Items.Single().AssignedDrivers);
        Assert.Equal(_driverB.Id, (await _b.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers")).Items.Single().Id);
    }

    [Fact]
    public async Task AnotherOrganisationsLicenceToDoIsNotSeenClosedOrRecalculated()
    {
        // specs/vehicles.md, "Driver licences and their reminder", criterion 8.
        var todo = (await _b.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items.Single(t => t.Source == "driver_licence");
        await _a.LinkAsync(await _a.AddAsync("Aye driver"), _data.OrgAdminA.Id);

        Assert.Empty((await _a.ReadAsync<PagedResponse<TodoResponse>>($"/api/todos?tenantId={_data.TenantB}")).Items);
        foreach (var action in new[] { "done", "dismiss" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await _a.StatusAsync(HttpMethod.Post, $"/api/todos/{todo.Id}/{action}", new { rowVersion = todo.RowVersion }));
        }

        Assert.Equal(new DriverLicenceCountsResponse(0, 0), (await _a.ReadAsync<DashboardResponse>("/api/dashboard")).DriverLicences);
        Assert.Equal(0, (await _a.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers?licenceStatus=overdue")).Total);
        Assert.Null((await _a.ReadAsync<MyLicenceResponse>($"/api/auth/me/licence?tenantId={_data.TenantB}")).ExpiresOn);

        // B's to-do is taken away behind the job's back: A's run does not bring it back, B's own does.
        await TestDatabases.ExecuteAsync(postgres.ConnectionString, "DELETE FROM todo WHERE id = @id", new NpgsqlParameter("id", todo.Id));
        await RecalculateAsync(_data.TenantA);
        Assert.DoesNotContain((await _b.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items, t => t.Source == "driver_licence");
        await RecalculateAsync(_data.TenantB);
        Assert.Contains((await _b.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items, t => t.Source == "driver_licence");
        await AssertBUnchangedAsync();
    }

    private async Task RecalculateAsync(Guid tenantId)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RecalculateOrganisationAsync(CancellationToken.None);
    }

    private async Task AssertBUnchangedAsync() =>
        Assert.Equal(JsonSerializer.Serialize(_driverB), JsonSerializer.Serialize(await _b.DriverAsync(_driverB.Id)));
}
