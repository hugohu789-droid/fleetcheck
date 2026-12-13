using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// specs/roles-and-permissions.md, 3.6, criterion 7 (SPEC 7.1 rules 2 and 7): two organisations, each with a Driver user,
/// their driver and one assigned vehicle with an overdue WoF. Neither sees, changes or counts anything of the other's.
/// </summary>
public sealed class VehicleScopeTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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

    [Fact]
    public async Task EachOrganisationsDriverUserReachesOnlyTheirOwnVehicle()
    {
        var (userA, vehicleA) = await AddDriverAsync(_data.TenantA, _data.OrgAdminA, "AONLY1");
        var (userB, vehicleB) = await AddDriverAsync(_data.TenantB, _data.OrgAdminB, "BONLY1");

        foreach (var (user, plate, other, otherUser) in new[] { (userA, "AONLY1", vehicleB, userB), (userB, "BONLY1", vehicleA, userA) })
        {
            var list = await user.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles");
            Assert.Equal((1, plate), (list.Total, list.Items.Single().Plate));
            Assert.Equal(1, (await user.ReadAsync<DashboardResponse>("/api/dashboard")).ComplianceCounts.Overdue);
            Assert.Equal(plate, (await user.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items.Single().Vehicle!.Plate);

            // The other's vehicle and to-do, with the real row version: 404, and nothing changes.
            var todo = (await otherUser.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items.Single();
            Assert.Equal(HttpStatusCode.NotFound, await user.StatusAsync(HttpMethod.Get, $"/api/vehicles/{other}"));
            Assert.Equal(HttpStatusCode.NotFound, await user.StatusAsync(HttpMethod.Post, $"/api/vehicles/{other}/odometer-readings", new { readingKm = 10 }));
            Assert.Equal(HttpStatusCode.NotFound, await user.StatusAsync(HttpMethod.Post, $"/api/vehicles/{other}/records", WofRecord()));
            foreach (var action in new[] { "done", "dismiss" })
            {
                Assert.Equal(HttpStatusCode.NotFound, await user.StatusAsync(HttpMethod.Post, $"/api/todos/{todo.Id}/{action}", new { rowVersion = todo.RowVersion }));
            }

            // The other driver's own assignment, which they could return themselves ("Vehicle log", task 1, criterion 6).
            var assignment = (await otherUser.ReadAsync<VehicleResponse>($"/api/vehicles/{other}")).MyAssignmentId;
            Assert.Equal(HttpStatusCode.NotFound, await user.StatusAsync(HttpMethod.Post, $"/api/vehicle-assignments/{assignment}/return", new { readingKm = 10 }));
            Assert.Equal(assignment, (await otherUser.ReadAsync<VehicleResponse>($"/api/vehicles/{other}")).MyAssignmentId);

            Assert.Equal(todo.RowVersion, (await otherUser.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items.Single().RowVersion);
            var unchanged = await VehicleTestData.LoadAsync(_factory, plate == "AONLY1" ? _data.TenantB : _data.TenantA, other);
            Assert.Equal((1, 0), (unchanged.Records, unchanged.Readings));
        }
    }

    private async Task<(DriverCalls User, Guid Vehicle)> AddDriverAsync(Guid tenantId, TestAccount orgAdmin, string plate)
    {
        var admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, orgAdmin));
        var account = await AuthTestData.AddNamedAppUserAsync(_factory, tenantId, "Driver", SystemRoles.Driver);
        var vehicle = await VehicleTestData.AddVehicleAsync(_factory, tenantId, plate);
        Assert.Equal(HttpStatusCode.Created, await admin.StatusAsync(HttpMethod.Post, $"/api/vehicles/{vehicle}/records", WofRecord()));
        var driver = await admin.LinkAsync(await admin.AddAsync("Driver"), account.Id);
        await admin.ReadAsync<VehicleAssignmentResponse>("/api/vehicle-assignments", HttpMethod.Post, new { vehicleId = vehicle, driverId = driver.Id });
        return (new DriverCalls(_client, await AuthTestData.SignInAsync(_client, account)), vehicle);
    }

    private static object WofRecord() => new { obligationCode = "wof", issuedOn = "2026-06-01", expiryDate = "2026-12-01" };
}
