using System.Net;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 2, criterion 8 (SPEC 7.1 rules 2, 3 and 7): another organisation's
/// entry or vehicle is 404 on every endpoint, with its real ID and row version, and nothing changes.
/// </summary>
public sealed class LogEntryTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _entries = "/api/log-entries";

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
    public async Task NeitherOrganisationReachesTheOthersEntriesOrVehicles()
    {
        var a = await AddAsync(_data.TenantA, _data.OrgAdminA, "ALOG1", 10);
        var b = await AddAsync(_data.TenantB, _data.OrgAdminB, "BLOG1", 20);

        foreach (var (own, other, otherTenant) in new[] { (a, b, _data.TenantB), (b, a, _data.TenantA) })
        {
            var list = await own.Admin.ReadAsync<LogEntryListResponse>(_entries);
            Assert.Equal((1, own.Entry.Amount, own.Entry.Id), (list.Total, (decimal?)list.TotalAmount, list.Items.Single().Id));
            Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Get, $"{_entries}?vehicleId={other.Vehicle}"));

            // Also with the other's tenant ID in the body, which is ignored.
            var body = new { tenantId = otherTenant, vehicleId = other.Vehicle, type = "tolls", date = own.Entry.Date, amount = 1, odometerKm = 5_000, rowVersion = other.Entry.RowVersion };
            Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Post, _entries, body));
            Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Put, $"{_entries}/{other.Entry.Id}", body));
            Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Post, $"{_entries}/{other.Entry.Id}/remove", new { rowVersion = other.Entry.RowVersion }));
            Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(
                HttpMethod.Post, $"/api/vehicles/{other.Vehicle}/records", new { obligationCode = "wof", issuedOn = own.Entry.Date, expiryDate = "2099-01-01", amount = 5 }));

            var unchanged = await other.Admin.ReadAsync<LogEntryListResponse>(_entries);
            Assert.Equivalent(other.Entry, Assert.Single(unchanged.Items), strict: true);
            var vehicle = await VehicleTestData.LoadAsync(_factory, otherTenant, other.Vehicle);
            Assert.Equal((0, 0), (vehicle.Records, vehicle.Readings));
        }
    }

    [Fact]
    public async Task AnotherOrganisationsRecordGetsNoCost()
    {
        var a = await AddAsync(_data.TenantA, _data.OrgAdminA, "ALOG3", 10);
        var b = await AddAsync(_data.TenantB, _data.OrgAdminB, "BLOG3", 20);
        var record = (await b.Admin.ReadAsync<VehicleResponse>(
            $"/api/vehicles/{b.Vehicle}/records", HttpMethod.Post, new { obligationCode = "wof", issuedOn = b.Entry.Date, expiryDate = "2099-01-01" })).Records.Single();

        // Under B's vehicle, and under A's own.
        foreach (var vehicle in new[] { b.Vehicle, a.Vehicle })
        {
            Assert.Equal(HttpStatusCode.NotFound, await a.Admin.StatusAsync(
                HttpMethod.Post, $"/api/vehicles/{vehicle}/records/{record.Id}/cost", new { amount = 5, tenantId = _data.TenantB }));
        }

        Assert.Equivalent(b.Entry, Assert.Single((await b.Admin.ReadAsync<LogEntryListResponse>(_entries)).Items), strict: true);
        Assert.Equivalent(a.Entry, Assert.Single((await a.Admin.ReadAsync<LogEntryListResponse>(_entries)).Items), strict: true);
    }

    [Fact]
    public async Task ThePlatformsSuperAdminReachesNone()
    {
        var a = await AddAsync(_data.TenantA, _data.OrgAdminA, "ALOG2", 10);
        var super = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.SuperAdmin));

        Assert.Equal(HttpStatusCode.Forbidden, await super.StatusAsync(HttpMethod.Get, _entries));
        Assert.Equal(HttpStatusCode.Forbidden, await super.StatusAsync(HttpMethod.Post, $"{_entries}/{a.Entry.Id}/remove", new { rowVersion = a.Entry.RowVersion }));
    }

    private async Task<(DriverCalls Admin, Guid Vehicle, LogEntryResponse Entry)> AddAsync(Guid tenantId, TestAccount account, string plate, decimal amount)
    {
        var admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, account));
        var vehicleId = await VehicleTestData.AddVehicleAsync(_factory, tenantId, plate);
        var entry = await admin.ReadAsync<LogEntryResponse>(_entries, HttpMethod.Post, new { vehicleId, type = "tolls", date = DriverCalls.Today(_factory), amount });
        return (admin, vehicleId, entry);
    }
}
