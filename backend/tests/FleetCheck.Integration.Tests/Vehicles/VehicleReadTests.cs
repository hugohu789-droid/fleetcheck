using System.Net;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;

namespace FleetCheck.Integration.Tests.Vehicles;

/// <summary>
/// specs/vehicles.md, Demo v1, part 1: the vehicles list (search, filters, sort, paging, archived hidden) and one
/// vehicle with its records and readings, for the Org Admin and the Org User; a platform user is refused. Each test
/// has its own two organisations (<see cref="AuthTestData"/>).
/// </summary>
public sealed class VehicleReadTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private static readonly DateTimeOffset _noon = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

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
    public async Task TheListHoldsTheVehiclesInPlateOrderWithArchivedOnesLeftOut()
    {
        var c = await AddAsync("ccc300");
        var a = await AddAsync("AAA100", status: OperationalStatus.OffRoad);
        var b = await AddAsync("BBB200");
        await AddAsync("ZZZ999", status: OperationalStatus.Archived);

        var page = await ListAsync("");

        Assert.Equal([a, b, c], page.Items.Select(v => v.Id));
        Assert.Equal((3, 1, 20), (page.Total, page.Page, page.PageSize));
        var first = page.Items[0];
        Assert.Equal(
            ("AAA100", "Toyota", "Hilux", 2021, "NZ", "off_road"),
            (first.Plate, first.Make, first.Model, first.Year, first.JurisdictionCode, first.OperationalStatus));

        // Stored upper-case, as the plate rule says.
        Assert.Equal("CCC300", page.Items[2].Plate);

        // No records yet: registration, WoF and RUC each miss their data, so unknown, not marked not road legal, and
        // nothing has a due date to be next (specs/compliance-engine.md, Demo v1).
        Assert.All(page.Items, v => Assert.Equal(("unknown", false, null), (v.ComplianceStatus, v.NotRoadLegal, v.NextDue)));
    }

    [Theory]
    [InlineData("archived", new[] { "ARC1" })]
    [InlineData("off_road", new[] { "OFF1" })]
    [InlineData("in_service", new[] { "INS1", "INS2" })]
    public async Task TheOperationalStatusFilterKeepsThatStatusOnly(string status, string[] plates)
    {
        await AddAsync("INS1");
        await AddAsync("INS2");
        await AddAsync("OFF1", status: OperationalStatus.OffRoad);
        await AddAsync("ARC1", status: OperationalStatus.Archived);

        var page = await ListAsync($"operationalStatus={status}");

        Assert.Equal(plates, page.Items.Select(v => v.Plate));
        Assert.Equal(plates.Length, page.Total);
    }

    [Theory]
    [InlineData("kft", new[] { "KFT101", "KFT202" })] // Part of the plate, any case.
    [InlineData("ISUZU", new[] { "KFT101" })] // The make, any case.
    [InlineData("transit", new[] { "HBR520" })] // The model.
    [InlineData("  202 ", new[] { "KFT202" })] // Trimmed.
    [InlineData("%", new string[0])] // A wildcard character is matched as typed.
    [InlineData("_", new string[0])]
    public async Task SearchMatchesPlateMakeOrModelWithoutRegardToCase(string search, string[] plates)
    {
        await AddAsync("KFT101", make: "Isuzu", model: "FVR");
        await AddAsync("KFT202", make: "Toyota", model: "Hilux");
        await AddAsync("HBR520", make: "Ford", model: "Transit");

        var page = await ListAsync($"search={Uri.EscapeDataString(search)}");

        Assert.Equal(plates, page.Items.Select(v => v.Plate));
    }

    [Theory]
    [InlineData("complianceStatus=unknown", 2)]
    [InlineData("complianceStatus=ok", 0)]
    [InlineData("complianceStatus=due_soon", 0)]
    [InlineData("complianceStatus=overdue", 0)]
    [InlineData("notRoadLegal=true", 0)]
    public async Task AVehicleWithNoRecordsIsUnknownAndNotMarkedNotRoadLegal(string query, int count)
    {
        await AddAsync("AAA1");
        await AddAsync("BBB2");

        var page = await ListAsync(query);

        Assert.Equal((count, count), (page.Items.Count, page.Total));
    }

    [Theory]
    [InlineData("sort=plate", new[] { "AAA1", "BBB2", "CCC3" })]
    [InlineData("sort=-plate", new[] { "CCC3", "BBB2", "AAA1" })]
    [InlineData("sort=nextDueDate", new[] { "AAA1", "BBB2", "CCC3" })] // No vehicle has a record, so none has a due date.
    [InlineData("sort=-complianceStatus", new[] { "AAA1", "BBB2", "CCC3" })] // Every vehicle misses its records: unknown.
    public async Task EachSortIsAccepted(string query, string[] plates)
    {
        await AddAsync("BBB2");
        await AddAsync("CCC3");
        await AddAsync("AAA1");

        var page = await ListAsync(query);

        Assert.Equal(plates, page.Items.Select(v => v.Plate));
    }

    [Theory]
    [InlineData("sort=make", "sort")]
    [InlineData("sort=--plate", "sort")]
    [InlineData("operationalStatus=InService", "operationalStatus")]
    [InlineData("complianceStatus=missing_data", "complianceStatus")]
    [InlineData("notRoadLegal=false", "notRoadLegal")]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("page=21474838&pageSize=100", "page")]
    public async Task AnUnknownValueIsRefusedWithTheFieldNamed(string query, string field)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/vehicles?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
    }

    [Fact]
    public async Task PagesFollowOnWithoutOverlap()
    {
        foreach (var plate in new[] { "A1", "B2", "C3", "D4", "E5" })
        {
            await AddAsync(plate);
        }

        var plates = new List<string>();
        for (var number = 1; number <= 3; number++)
        {
            var page = await ListAsync($"page={number}&pageSize=2");
            Assert.Equal((5, number, 2), (page.Total, page.Page, page.PageSize));
            plates.AddRange(page.Items.Select(v => v.Plate));
        }

        Assert.Equal(["A1", "B2", "C3", "D4", "E5"], plates);
    }

    [Fact]
    public async Task TheVehicleHasItsFactsRecordsNewestFirstAndItsLatestReadings()
    {
        var id = await AddAsync("KFT202");
        var older = new ComplianceRecord(id, ObligationCode.Wof, new DateOnly(2025, 8, 20), new DateOnly(2026, 8, 20), null, "WOF-1", null);
        var newer = new ComplianceRecord(id, ObligationCode.Wof, new DateOnly(2026, 8, 20), new DateOnly(2027, 8, 20), null, "WOF-2", "Passed");
        var ruc = new ComplianceRecord(id, ObligationCode.Ruc, new DateOnly(2026, 3, 1), null, 96_000, null, null);

        // Entered out of order: the page sorts by the issue date, not by when a record was entered.
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, newer);
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, older);
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, ruc);
        for (var i = 0; i < 22; i++)
        {
            await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 80_000 + (i * 100), _noon.AddDays(i));
        }

        var vehicle = await GetAsync(id);

        Assert.Equal(
            ("KFT202", "JTDKB20U403456789", "commercial", 3_210, "diesel", new DateOnly(2021, 5, 3), new DateOnly(2021, 4, 1), "in_service"),
            (vehicle.Plate, vehicle.Vin, vehicle.Use, vehicle.GvmKg, vehicle.FuelType, vehicle.FirstRegisteredNz, vehicle.FirstRegisteredAnywhere, vehicle.OperationalStatus));
        Assert.Equal([newer.Id, ruc.Id, older.Id], vehicle.Records.Select(r => r.Id));
        var shown = vehicle.Records[0];
        Assert.Equal(
            ("wof", new DateOnly(2026, 8, 20), (DateOnly?)new DateOnly(2027, 8, 20), (int?)null, "WOF-2", "Passed"),
            (shown.ObligationCode, shown.IssuedOn, shown.ExpiryDate, shown.EndOdometerKm, shown.CertificateNumber, shown.Notes));
        Assert.Equal(("ruc", (int?)96_000, (DateOnly?)null), (vehicle.Records[1].ObligationCode, vehicle.Records[1].EndOdometerKm, vehicle.Records[1].ExpiryDate));

        // The latest 20 of 22 readings, newest first; the odometer is the latest.
        Assert.Equal(Enumerable.Range(2, 20).Reverse().Select(i => 80_000 + (i * 100)), vehicle.OdometerReadings.Select(r => r.ReadingKm));
        Assert.Equal((82_100, "manual", _noon.AddDays(21)), (vehicle.Odometer?.ReadingKm, vehicle.Odometer?.Source, vehicle.Odometer?.RecordedAt));
        // Its due items come from the latest WoF and the RUC licence; no registration record yet.
        Assert.Equal(
            [("rego", null, null, "registration expiry date"), ("wof", new DateOnly(2027, 8, 20), null, null), ("ruc", null, 96_000, null)],
            vehicle.DueItems.Select(d => (d.ObligationCode, d.DueDate, d.DueOdometerKm, d.MissingFact)));
        Assert.NotEqual(0u, vehicle.RowVersion);
    }

    [Fact]
    public async Task AVehicleWithNoHistoryHasNoOdometer()
    {
        var id = await AddAsync("NEW1");

        var vehicle = await GetAsync(id);

        Assert.Null(vehicle.Odometer);
        Assert.Empty(vehicle.Records);
        Assert.Empty(vehicle.OdometerReadings);
    }

    [Fact]
    public async Task AMadeUpIdIsNotFound()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/vehicles/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TheOrgUserReadsTheListAndAVehicle()
    {
        var id = await AddAsync("USR1");
        var token = await AuthTestData.SignInAsync(_client, _data.OrgUserA);

        using var list = await UserCalls.GetAsync(_client, token, "/api/vehicles");
        using var one = await UserCalls.GetAsync(_client, token, $"/api/vehicles/{id}");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (list.StatusCode, one.StatusCode));
        Assert.Equal([id], (await VehicleTestData.ReadPageAsync(list)).Items.Select(v => v.Id));
    }

    [Fact]
    public async Task APlatformUserIsForbiddenAndNoTokenIsUnauthorised()
    {
        var id = await AddAsync("PLT1");
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        using var list = await UserCalls.GetAsync(_client, token, "/api/vehicles");
        using var one = await UserCalls.GetAsync(_client, token, $"/api/vehicles/{id}");
        using var anonymous = await UserCalls.GetAsync(_client, null, "/api/vehicles");

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (list.StatusCode, one.StatusCode, anonymous.StatusCode));
    }

    private Task<Guid> AddAsync(string plate, string make = "Toyota", string model = "Hilux", OperationalStatus status = OperationalStatus.InService) =>
        VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, plate, make, model, status);

    private async Task<Application.Common.PagedResponse<Application.Vehicles.VehicleSummaryResponse>> ListAsync(string query)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        using var response = await UserCalls.GetAsync(_client, token, $"/api/vehicles?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await VehicleTestData.ReadPageAsync(response);
    }

    private async Task<Application.Vehicles.VehicleResponse> GetAsync(Guid id)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        using var response = await UserCalls.GetAsync(_client, token, $"/api/vehicles/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }
}
