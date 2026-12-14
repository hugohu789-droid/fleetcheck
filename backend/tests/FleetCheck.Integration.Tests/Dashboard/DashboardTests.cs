using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FleetCheck.Application.Common;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Todos;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Dashboard;

/// <summary>
/// specs/dashboard.md, Demo v1, against the API and PostgreSQL: the counts match the vehicles' stored statuses with
/// archived vehicles left out (criterion 1), and the next 30 days hold overdue items first, then items due up to today
/// plus 30 by date (criterion 2). Each test uses its own organisation A, so the counts are exact. "Today" is fixed at
/// 12 December 2026.
/// </summary>
public sealed class DashboardTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly FixedBusinessDate _today = new(new DateOnly(2026, 12, 12));

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private string _token = null!; // As above: the Org Admin of A.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<IBusinessDate>(_today));
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task AnOrganisationWithNoVehiclesHasZerosAndEmptyLists()
    {
        var dashboard = await GetAsync(_token);

        Assert.Equal(new ComplianceCountsResponse(0, 0, 0, 0), dashboard.ComplianceCounts);
        Assert.Equal(0, dashboard.NotRoadLegalCount);
        Assert.Equal(
            [("rego", "Registration", 0, 0), ("wof", "Warrant of Fitness", 0, 0), ("cof", "Certificate of Fitness", 0, 0), ("ruc", "Road user charges", 0, 0)],
            dashboard.DueByObligation.Select(d => (d.ObligationCode, d.ObligationName, d.DueSoon, d.Overdue)));
        Assert.Empty(dashboard.Next30Days);
    }

    [Fact]
    public async Task TheCountsMatchTheVehiclesStoredStatusesAndLeaveOutArchivedOnes()
    {
        // Overdue and not road legal: registration expired.
        var overdue = await CreateAsync("DOVR");
        await CompleteAsync(overdue.Id, rego: "2026-12-01", wof: "2027-06-01", rucEndKm: 99_000);

        // Overdue but road legal: only the RUC is overdue (reading at the end reading).
        var rucOverdue = await CreateAsync("DRUC");
        await CompleteAsync(rucOverdue.Id, rego: "2027-06-01", wof: "2027-06-01", rucEndKm: 50_000);

        // Due soon: the WoF expires within 30 days.
        var soon = await CreateAsync("DSON");
        await CompleteAsync(soon.Id, rego: "2027-06-01", wof: "2026-12-20", rucEndKm: 99_000);

        // Ok: everything well ahead.
        var ok = await CreateAsync("DOK1");
        await CompleteAsync(ok.Id, rego: "2027-06-01", wof: "2027-06-01", rucEndKm: 99_000);

        // Unknown: no records at all.
        await CreateAsync("DUNK");

        // Archived, and overdue: left out of everything.
        var archived = await CreateAsync("DARC", "off_road");
        await CompleteAsync(archived.Id, rego: "2026-12-01", wof: "2026-12-01", rucEndKm: 50_000);
        await ArchiveAsync(archived.Id);

        var dashboard = await GetAsync(_token);

        Assert.Equal(new ComplianceCountsResponse(Ok: 1, DueSoon: 1, Overdue: 2, Unknown: 1), dashboard.ComplianceCounts);
        Assert.Equal(1, dashboard.NotRoadLegalCount);
        Assert.Equal(
            [("rego", 0, 1), ("wof", 1, 0), ("cof", 0, 0), ("ruc", 0, 1)],
            dashboard.DueByObligation.Select(d => (d.ObligationCode, d.DueSoon, d.Overdue)));
        Assert.DoesNotContain(dashboard.Next30Days, d => d.Plate == "DARC");
    }

    [Fact]
    public async Task TheNext30DaysHoldOverdueItemsFirstThenItemsUpToTodayPlus30ByDate()
    {
        var a = await CreateAsync("NXA");
        await AddRecordAsync(a.Id, "rego", "2026-01-01", "2026-12-05"); // Overdue.
        await AddRecordAsync(a.Id, "wof", "2026-01-01", "2027-01-11"); // Today plus 30: in.
        var b = await CreateAsync("NXB");
        await AddRecordAsync(b.Id, "rego", "2026-01-01", "2026-11-30"); // Overdue, earlier.
        await AddRecordAsync(b.Id, "wof", "2026-01-01", "2027-01-12"); // Today plus 31: out.
        var c = await CreateAsync("NXC");
        await AddRecordAsync(c.Id, "wof", "2026-01-01", "2026-12-12"); // Today: due soon, in.

        var next = (await GetAsync(_token)).Next30Days;

        Assert.Equal(
            [
                (new DateOnly(2026, 11, 30), "NXB", "Registration", "overdue"),
                (new DateOnly(2026, 12, 5), "NXA", "Registration", "overdue"),
                (new DateOnly(2026, 12, 12), "NXC", "Warrant of Fitness", "due_soon"),
                (new DateOnly(2027, 1, 11), "NXA", "Warrant of Fitness", "due_soon"),
            ],
            next.Select(d => (d.Date, d.Plate, d.ObligationName, d.Status)));
        Assert.Equal(b.Id, next[0].VehicleId);
    }

    [Fact]
    public async Task AnOrgUserSeesTheWholeOrganisation()
    {
        var vehicle = await CreateAsync("USRD");
        await AddRecordAsync(vehicle.Id, "rego", "2026-01-01", "2026-12-05");

        // The Organisation User role reaches every vehicle (specs/roles-and-permissions.md, 3.6), but not the drivers.
        var dashboard = await GetAsync(await AuthTestData.SignInAsync(_client, _data.OrgUserA));

        Assert.Equivalent(await GetAsync(_token) with { DriverLicences = null }, dashboard, strict: true);
        Assert.Contains(dashboard.Next30Days, d => d.VehicleId == vehicle.Id);
    }

    [Fact]
    public async Task APlatformUserGets403()
    {
        using var response = await UserCalls.GetAsync(_client, await AuthTestData.SignInAsync(_client, _data.SuperAdmin), "/api/dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NobodySignedInGets401()
    {
        using var response = await UserCalls.GetAsync(_client, null, "/api/dashboard");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<DashboardResponse> GetAsync(string token)
    {
        using var response = await UserCalls.GetAsync(_client, token, "/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<DashboardResponse>() ?? throw new InvalidOperationException("No body in the dashboard response.");
    }

    // A light diesel commercial vehicle: registration, WoF and RUC apply.
    private async Task<VehicleResponse> CreateAsync(string plate, string status = "in_service")
    {
        var body = VehicleTestData.VehicleBody(plate);
        body["operationalStatus"] = status;
        using var response = await VehicleTestData.SendAsync(_client, _token, HttpMethod.Post, "/api/vehicles", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }

    // Registration and WoF records with these expiries, a RUC licence to this end reading, and a reading of 50,000 km.
    private async Task CompleteAsync(Guid id, string rego, string wof, int rucEndKm)
    {
        await AddRecordAsync(id, "rego", "2026-01-01", rego);
        await AddRecordAsync(id, "wof", "2026-01-01", wof);
        await AddRecordAsync(id, "ruc", "2026-01-01", null, rucEndKm);
        using var reading = await VehicleTestData.SendAsync(
            _client, _token, HttpMethod.Post, $"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = 50_000 });
        Assert.Equal(HttpStatusCode.Created, reading.StatusCode);
    }

    private async Task AddRecordAsync(Guid id, string code, string issuedOn, string? expiryDate, int? endOdometerKm = null)
    {
        using var response = await VehicleTestData.SendAsync(_client, _token, HttpMethod.Post, $"/api/vehicles/{id}/records", new JsonObject
        {
            ["obligationCode"] = code,
            ["issuedOn"] = issuedOn,
            ["expiryDate"] = expiryDate,
            ["endOdometerKm"] = endOdometerKm,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task ArchiveAsync(Guid id)
    {
        using var read = await UserCalls.GetAsync(_client, _token, $"/api/vehicles/{id}");
        var vehicle = await VehicleTestData.ReadVehicleAsync(read);
        using var response = await VehicleTestData.SendAsync(
            _client, _token, HttpMethod.Post, $"/api/vehicles/{id}/status",
            new JsonObject { ["operationalStatus"] = "archived", ["rowVersion"] = vehicle.RowVersion });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
