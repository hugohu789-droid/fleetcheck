using System.Net;
using FleetCheck.Application.Files;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Files;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 3, criterion 5 (SPEC 7.1 rules 2, 3 and 7): another organisation's
/// file is not opened or removed, and none is added to its entries and records; each is 404 and nothing changes.
/// </summary>
public sealed class FileTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly FileTestData _files = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, settings: _files.Settings);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _files.Dispose();
    }

    [Fact]
    public async Task NeitherOrganisationReachesTheOthersFiles()
    {
        var a = await AddAsync(_data.OrgAdminA, _data.TenantA, "AFILE");
        var b = await AddAsync(_data.OrgAdminB, _data.TenantB, "BFILE");
        var kept = _files.Kept;
        Assert.Equal(4, kept.Count);

        foreach (var (own, other, otherTenant) in new[] { (a, b, _data.TenantB), (b, a, _data.TenantA) })
        {
            foreach (var file in new[] { other.OfEntry, other.OfRecord })
            {
                Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Get, $"/api/files/{file.Id}"));
                Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Post, $"/api/files/{file.Id}/remove"));
            }

            // Also with the other's tenant ID in the form, which is ignored.
            foreach (var path in new[] { other.EntryPath, other.RecordPath })
            {
                var form = FileTestData.Form(FileTestData.Jpeg, $"../{otherTenant}/x.jpg");
                form.Add(new StringContent(otherTenant.ToString()), "tenantId");
                Assert.Equal(HttpStatusCode.NotFound, await own.Admin.StatusAsync(HttpMethod.Post, path, form));
            }

            Assert.Equal([other.OfEntry], (await other.Admin.ReadAsync<LogEntryListResponse>("/api/log-entries")).Items.Single().Files);
            Assert.Equal([other.OfRecord], (await other.Admin.ReadAsync<VehicleResponse>($"/api/vehicles/{other.Vehicle}")).Records.Single().Files);
        }

        Assert.Equal(kept, _files.Kept);
    }

    [Fact]
    public async Task ThePlatformsSuperAdminReachesNone()
    {
        var a = await AddAsync(_data.OrgAdminA, _data.TenantA, "AFILE2");
        var super = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.SuperAdmin));

        Assert.Equal(HttpStatusCode.Forbidden, await super.StatusAsync(HttpMethod.Get, $"/api/files/{a.OfEntry.Id}"));
        Assert.Equal(HttpStatusCode.Forbidden, await super.StatusAsync(HttpMethod.Post, $"/api/files/{a.OfEntry.Id}/remove"));
        Assert.Equal(HttpStatusCode.Forbidden, await super.StatusAsync(HttpMethod.Post, a.EntryPath, FileTestData.Form(FileTestData.Jpeg)));
        Assert.Equal(HttpStatusCode.Forbidden, await super.StatusAsync(HttpMethod.Post, a.RecordPath, FileTestData.Form(FileTestData.Jpeg)));
    }

    private async Task<Own> AddAsync(TestAccount account, Guid tenantId, string plate)
    {
        var admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, account));
        var vehicle = await VehicleTestData.AddVehicleAsync(_factory, tenantId, plate);
        var today = DriverCalls.Today(_factory);
        var entry = await admin.ReadAsync<LogEntryResponse>("/api/log-entries", HttpMethod.Post, new { vehicleId = vehicle, type = "tolls", date = today, amount = 5 });
        var record = (await admin.ReadAsync<VehicleResponse>(
            $"/api/vehicles/{vehicle}/records", HttpMethod.Post, new { obligationCode = "wof", issuedOn = today, expiryDate = "2099-01-01" })).Records.Single();
        var entryPath = $"/api/log-entries/{entry.Id}/files";
        var recordPath = $"/api/compliance-records/{record.Id}/files";
        return new Own(
            admin,
            vehicle,
            entryPath,
            recordPath,
            await admin.ReadAsync<FileResponse>(entryPath, HttpMethod.Post, FileTestData.Form(FileTestData.Jpeg)),
            await admin.ReadAsync<FileResponse>(recordPath, HttpMethod.Post, FileTestData.Form(FileTestData.Png, "wof.png")));
    }

    private sealed record Own(DriverCalls Admin, Guid Vehicle, string EntryPath, string RecordPath, FileResponse OfEntry, FileResponse OfRecord);
}
