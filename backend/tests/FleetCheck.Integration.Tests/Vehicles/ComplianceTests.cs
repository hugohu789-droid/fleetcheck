using System.Net;
using System.Text.Json.Nodes;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace FleetCheck.Integration.Tests.Vehicles;

/// <summary>
/// specs/compliance-engine.md, Demo v1, against the API and PostgreSQL: due items are recalculated in the same request
/// as a write (criterion 7), shown on the vehicle and the list with their filters and sorts, moved on by the daily job
/// as days pass, and a not road legal vehicle cannot be moved to in service (criterion 8). "Today" is the
/// organisation's date in Auckland (criterion 6).
/// </summary>
/// <remarks>
/// "Today" is fixed at 12 December 2026 by replacing <see cref="IBusinessDate"/>, not the clock: access tokens are
/// checked against the real time, so a clock moved to a fixed day would make them invalid. The real
/// <see cref="IBusinessDate"/> is tested on its own below, with a fake clock.
/// </remarks>
public sealed class ComplianceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task ANewVehicleWithNoRecordsMissesEachObligationsData()
    {
        var vehicle = await CreateAsync("NEW1");

        Assert.Equal(("unknown", false, null), (vehicle.ComplianceStatus, vehicle.NotRoadLegal, vehicle.NextDue));
        Assert.Equal(
            [("rego", "missing_data", "registration expiry date"), ("wof", "missing_data", "last WoF expiry date"), ("ruc", "missing_data", "RUC licence end reading")],
            vehicle.DueItems.Select(d => (d.ObligationCode, d.Status, d.MissingFact)));
        var rego = vehicle.DueItems[0];
        Assert.Equal(
            ("Registration", "nz.rego", 1, "https://www.nzta.govt.nz/vehicles/licensing-rego/getting-your-vehicle-licence-rego"),
            (rego.ObligationName, rego.Rule.Code, rego.Rule.Version, rego.Rule.SourceUrl));
    }

    [Fact]
    public async Task AddingARecordChangesTheDueItemsAndTheStatusAtOnce()
    {
        var vehicle = await CreateAsync("REC1");

        vehicle = await AddRecordAsync(vehicle.Id, "rego", "2026-01-10", "2026-12-11", null, "L-1");

        // Expired yesterday: overdue, and registration makes the vehicle not road legal (FR-V7).
        var rego = Assert.Single(vehicle.DueItems, d => d.ObligationCode == "rego");
        Assert.Equal(("overdue", new DateOnly(2026, 12, 11), (string?)null), (rego.Status, rego.DueDate, rego.MissingFact));
        Assert.Equal("Registration expired on 11 December 2026 (Registration record L-1, issued 10 January 2026).", rego.Reason);
        Assert.Equal(("overdue", true), (vehicle.ComplianceStatus, vehicle.NotRoadLegal));
        Assert.Equal(new NextDueResponse("Registration", "overdue", new DateOnly(2026, 12, 11), null), vehicle.NextDue);

        // A renewal issued today replaces it at once: the latest record by issue date counts.
        vehicle = await AddRecordAsync(vehicle.Id, "rego", "2026-12-12", "2027-12-11", null, "L-2");

        rego = Assert.Single(vehicle.DueItems, d => d.ObligationCode == "rego");
        Assert.Equal(("ok", new DateOnly(2027, 12, 11)), (rego.Status, rego.DueDate));
        Assert.False(vehicle.NotRoadLegal);
    }

    [Fact]
    public async Task AnOlderRecordEnteredLaterDoesNotReplaceTheLatest()
    {
        var vehicle = await CreateAsync("OLD1");
        await AddRecordAsync(vehicle.Id, "wof", "2026-08-01", "2027-08-01", null, "NEW");

        vehicle = await AddRecordAsync(vehicle.Id, "wof", "2025-08-01", "2026-08-01", null, "OLD");

        Assert.Equal(new DateOnly(2027, 8, 1), Assert.Single(vehicle.DueItems, d => d.ObligationCode == "wof").DueDate);
    }

    [Fact]
    public async Task AddingAReadingMovesRucOnByDistance()
    {
        var vehicle = await CreateAsync("RUC1");
        vehicle = await AddRecordAsync(vehicle.Id, "ruc", "2026-10-01", null, 96_000, "R-1");
        Assert.Equal(("missing_data", "odometer reading"), RucOf(vehicle));

        vehicle = await AddReadingAsync(vehicle.Id, 94_999);
        Assert.Equal(("ok", (string?)null), RucOf(vehicle));

        vehicle = await AddReadingAsync(vehicle.Id, 95_000);
        Assert.Equal(("due_soon", (string?)null), RucOf(vehicle));

        vehicle = await AddReadingAsync(vehicle.Id, 96_000);
        Assert.Equal(("overdue", (string?)null), RucOf(vehicle));

        // RUC is not one of the obligations that make a vehicle not road legal (FR-V7).
        Assert.Equal(("overdue", false), (vehicle.ComplianceStatus, vehicle.NotRoadLegal));
    }

    [Fact]
    public async Task EditingTheFactsRecalculatesWhichObligationsApply()
    {
        var vehicle = await CreateAsync("EDT1");
        var body = VehicleTestData.VehicleBody("EDT1", vehicle.RowVersion);
        body["fuelType"] = "petrol";
        body["use"] = "rental";

        using var response = await SendAsync(HttpMethod.Put, $"/api/vehicles/{vehicle.Id}", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        vehicle = await VehicleTestData.ReadVehicleAsync(response);

        // A light rental needs a CoF instead of a WoF, and a petrol vehicle pays no RUC.
        Assert.Equal(["rego", "cof"], vehicle.DueItems.Select(d => d.ObligationCode));
    }

    [Fact]
    public async Task ARecalculationThatWaitedOnAWriteUsesTheFactsTheWriteCommitted()
    {
        var vehicle = await CreateAsync("RACE1");
        Assert.Contains(vehicle.DueItems, d => d.ObligationCode == "ruc");

        // Another write holds the vehicle's row and changes it from diesel to petrol, which pays no RUC.
        await using var writer = new NpgsqlConnection(postgres.ConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await using (var update = new NpgsqlCommand("UPDATE vehicle SET fuel_type = 'Petrol' WHERE id = @id", writer, transaction))
        {
            update.Parameters.AddWithValue("id", vehicle.Id);
            await update.ExecuteNonQueryAsync();
        }

        // The daily run reaches the vehicle and waits for its lock; then the write commits.
        var run = RunDailyAsync();
        await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, "FOR UPDATE");
        await transaction.CommitAsync();
        await run;

        // Facts read before the wait would still be diesel and keep the RUC item.
        Assert.Equal(["rego", "wof"], (await GetAsync(vehicle.Id)).DueItems.Select(d => d.ObligationCode));
    }

    [Fact]
    public async Task ANotRoadLegalVehicleCannotBeMovedToInService()
    {
        var vehicle = await CreateAsync("NRL1", "off_road");
        vehicle = await AddRecordAsync(vehicle.Id, "wof", "2025-12-01", "2026-12-01", null, null);
        Assert.True(vehicle.NotRoadLegal);

        using var refused = await SendAsync(
            HttpMethod.Post, $"/api/vehicles/{vehicle.Id}/status", new JsonObject { ["operationalStatus"] = "in_service", ["rowVersion"] = vehicle.RowVersion });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var problem = await UserCalls.ReadJsonAsync(refused);
        Assert.True(problem.GetProperty("errors").TryGetProperty("operationalStatus", out _));
        Assert.Equal("off_road", (await GetAsync(vehicle.Id)).OperationalStatus);

        // Once a new WoF is recorded it may return to service.
        vehicle = await AddRecordAsync(vehicle.Id, "wof", "2026-12-12", "2027-12-12", null, null);
        using var allowed = await SendAsync(
            HttpMethod.Post, $"/api/vehicles/{vehicle.Id}/status", new JsonObject { ["operationalStatus"] = "in_service", ["rowVersion"] = vehicle.RowVersion });

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task TheListFiltersAndSortsOnTheDueItems()
    {
        var overdue = await CreateAsync("AAA1");
        await AddRecordAsync(overdue.Id, "rego", "2026-01-01", "2026-12-01", null, null);
        var dueSoon = await CreateAsync("BBB2");
        await AddRecordAsync(dueSoon.Id, "rego", "2026-01-01", "2027-01-11", null, null);
        var later = await CreateAsync("CCC3");
        await AddRecordAsync(later.Id, "rego", "2026-06-01", "2027-06-01", null, null);
        var none = await CreateAsync("DDD4");

        Assert.Equal(["AAA1"], await PlatesAsync("notRoadLegal=true"));
        Assert.Equal(["AAA1"], await PlatesAsync("complianceStatus=overdue"));
        Assert.Equal(["BBB2"], await PlatesAsync("complianceStatus=due_soon"));

        // CCC3's registration is fine but its WoF and RUC miss their data; DDD4 has no record at all.
        Assert.Equal(["CCC3", "DDD4"], await PlatesAsync("complianceStatus=unknown"));
        Assert.Empty(await PlatesAsync("complianceStatus=ok"));

        // By next due date, vehicles with none last either way.
        Assert.Equal(["AAA1", "BBB2", "CCC3", "DDD4"], await PlatesAsync("sort=nextDueDate"));
        Assert.Equal(["CCC3", "BBB2", "AAA1", "DDD4"], await PlatesAsync("sort=-nextDueDate"));

        // Worst first, then by plate.
        Assert.Equal(["AAA1", "BBB2", "CCC3", "DDD4"], await PlatesAsync("sort=-complianceStatus"));

        var page = await ListAsync("search=AAA1");
        var summary = Assert.Single(page.Items);
        Assert.Equal(("overdue", true), (summary.ComplianceStatus, summary.NotRoadLegal));
        Assert.Equal(new NextDueResponse("Registration", "overdue", new DateOnly(2026, 12, 1), null), summary.NextDue);
        Assert.NotEqual(Guid.Empty, none.Id);
    }

    [Fact]
    public async Task TheListGivesTheDistanceLeftBesideTheNextDueDate()
    {
        var vehicle = await CreateAsync("KMS1");
        await AddRecordAsync(vehicle.Id, "rego", "2026-06-01", "2027-06-01", null, null);
        async Task<VehicleSummaryResponse> SummaryAsync() => Assert.Single((await ListAsync("search=KMS1")).Items);
        Assert.Null((await SummaryAsync()).NextDueDistance);

        // A licence end and no reading: the end is known, what is left is not.
        await AddRecordAsync(vehicle.Id, "ruc", "2026-06-01", null, 96_000, null);
        Assert.Equal((96_000, (int?)null), ((await SummaryAsync()).NextDueDistance!.DueOdometerKm, (await SummaryAsync()).NextDueDistance!.KmLeft));

        // From the latest reading, not the first; below zero once past the end. The date stays beside it.
        await AddReadingAsync(vehicle.Id, 90_000);
        await AddReadingAsync(vehicle.Id, 95_350);
        var summary = await SummaryAsync();
        Assert.Equal(new NextDueDistanceResponse("Road user charges", "due_soon", 96_000, 650), summary.NextDueDistance);
        Assert.Equal(new DateOnly(2027, 6, 1), summary.NextDue!.DueDate);

        await AddReadingAsync(vehicle.Id, 96_120);
        Assert.Equal(new NextDueDistanceResponse("Road user charges", "overdue", 96_000, -120), (await SummaryAsync()).NextDueDistance);
    }

    [Fact]
    public async Task TheDailyRecalculationMovesStatusesOnAsDaysPass()
    {
        var vehicle = await CreateAsync("DAY1");
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-12", "2027-01-12", null, null);
        Assert.Equal("ok", WofOf(await GetAsync(vehicle.Id)));

        // One day later the expiry is 30 days away: due soon once the daily job has run.
        _today.Date = _today.Date.AddDays(1);
        Assert.Equal("ok", WofOf(await GetAsync(vehicle.Id)));
        await RunDailyAsync();
        Assert.Equal("due_soon", WofOf(await GetAsync(vehicle.Id)));

        // The day after the expiry: overdue. The record's printed expiry is unchanged (FR-C4a).
        _today.Date = _today.Date.AddDays(31);
        await RunDailyAsync();
        var after = await GetAsync(vehicle.Id);
        Assert.Equal(("overdue", true), (WofOf(after), after.NotRoadLegal));
        Assert.Equal(new DateOnly(2027, 1, 12), Assert.Single(after.Records).ExpiryDate);
    }

    [Fact]
    public async Task TheDueItemsUseTheOrganisationsOwnTimeZone()
    {
        var vehicle = await CreateAsync("TZ1");
        await AddRecordAsync(vehicle.Id, "rego", "2026-06-13", "2026-12-12", null, null);

        // Recalculated by the real IBusinessDate at 11:30 UTC on 12 December: already the 13th in Auckland (UTC+13),
        // the day after the expiry; still the 12th in Sydney (UTC+11), the expiry day itself.
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 12, 11, 30, 0, TimeSpan.Zero));
        using var factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<TimeProvider>(clock));

        Assert.Equal("overdue", await RegoAfterDailyRunInAsync(factory, vehicle.Id, "Pacific/Auckland"));
        Assert.Equal("due_soon", await RegoAfterDailyRunInAsync(factory, vehicle.Id, "Australia/Sydney"));
    }

    [Theory]
    [InlineData("2026-12-11T10:59:59Z", "2026-12-11")] // 23:59:59 on 11 December in Auckland (NZDT, UTC+13).
    [InlineData("2026-12-11T11:00:00Z", "2026-12-12")] // Midnight: the 12th has started in Auckland.
    [InlineData("2026-06-11T11:59:59Z", "2026-06-11")] // Winter (NZST, UTC+12): 23:59:59.
    [InlineData("2026-06-11T12:00:00Z", "2026-06-12")]
    public void TodayIsTheOrganisationsDateInAuckland(string utc, string expected)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture));
        using var factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<TimeProvider>(clock));

        var today = factory.Services.GetRequiredService<IBusinessDate>().TodayIn("Pacific/Auckland");

        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), today);
    }

    /// <summary>A settable "today", the same in every time zone.</summary>
    private sealed class FixedBusinessDate(DateOnly date) : IBusinessDate
    {
        public DateOnly Date { get; set; } = date;

        public DateOnly Today => Date;

        public DateOnly TodayIn(string timeZone) => Date;
    }

    private static (string Status, string? MissingFact) RucOf(VehicleResponse vehicle)
    {
        var ruc = Assert.Single(vehicle.DueItems, d => d.ObligationCode == "ruc");
        Assert.Equal(96_000, ruc.DueOdometerKm);
        return (ruc.Status, ruc.MissingFact);
    }

    private static string WofOf(VehicleResponse vehicle) => Assert.Single(vehicle.DueItems, d => d.ObligationCode == "wof").Status;

    private async Task RunDailyAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RunDailyAsync(CancellationToken.None);
    }

    private async Task<string> RegoAfterDailyRunInAsync(ApiFactory factory, Guid vehicleId, string timeZone)
    {
        await TestDatabases.ExecuteAsync(
            postgres.ConnectionString,
            "UPDATE tenant SET time_zone = @zone WHERE id = @id",
            new NpgsqlParameter("zone", timeZone),
            new NpgsqlParameter("id", _data.TenantA));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RunDailyAsync(CancellationToken.None);
        }

        return Assert.Single((await GetAsync(vehicleId)).DueItems, d => d.ObligationCode == "rego").Status;
    }

    // A light diesel commercial vehicle (VehicleTestData.VehicleBody): registration, WoF and RUC apply.
    private async Task<VehicleResponse> CreateAsync(string plate, string status = "in_service")
    {
        var body = VehicleTestData.VehicleBody(plate);
        body["operationalStatus"] = status;
        using var response = await SendAsync(HttpMethod.Post, "/api/vehicles", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }

    private async Task<VehicleResponse> AddRecordAsync(Guid id, string code, string issuedOn, string? expiryDate, int? endOdometerKm, string? number)
    {
        using var response = await SendAsync(HttpMethod.Post, $"/api/vehicles/{id}/records", new JsonObject
        {
            ["obligationCode"] = code,
            ["issuedOn"] = issuedOn,
            ["expiryDate"] = expiryDate,
            ["endOdometerKm"] = endOdometerKm,
            ["certificateNumber"] = number,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }

    private async Task<VehicleResponse> AddReadingAsync(Guid id, int readingKm)
    {
        using var response = await SendAsync(HttpMethod.Post, $"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = readingKm });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }

    private async Task<VehicleResponse> GetAsync(Guid id)
    {
        using var response = await UserCalls.GetAsync(_client, _token, $"/api/vehicles/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }

    private async Task<PagedResponse<VehicleSummaryResponse>> ListAsync(string query)
    {
        using var response = await UserCalls.GetAsync(_client, _token, $"/api/vehicles?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await VehicleTestData.ReadPageAsync(response);
    }

    private async Task<List<string>> PlatesAsync(string query) => (await ListAsync(query)).Items.Select(v => v.Plate).ToList();

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, JsonNode body) =>
        VehicleTestData.SendAsync(_client, _token, method, path, body);
}
