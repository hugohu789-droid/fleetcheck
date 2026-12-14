using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Vehicles;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 1, criteria 1, 2, 4 and 5, and the first half of 3. The migration
/// of criterion 3 is in <c>Persistence/VehicleReturnMigrationTests</c>; criterion 6 in <c>TenantIsolation</c>.
/// </summary>
public sealed class VehicleLogTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private TestAccount _mia = null!; // As above: a user of A with the Driver role only.
    private DriverCalls _driver = null!; // As above: Mia.
    private DriverDetailResponse _miaDriver = null!; // As above: the driver linked to Mia.
    private DateOnly _today;
    private DateTimeOffset _yesterday;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA));
        _mia = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Mia Tane", SystemRoles.Driver);
        _miaDriver = await _admin.LinkAsync(await _admin.AddAsync("Mia"), _mia.Id);
        _driver = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _mia));
        _today = DriverCalls.Today(_factory);
        _yesterday = _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().AddDays(-1);
    }

    // The API's clock.
    private DateTimeOffset Now() => _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task RecordsAndReadingsNameWhoAddedThemAndTheSystemsOwnNameNobody()
    {
        var id = await AddVehicleAsync("LOG1");
        await VehicleTestData.AddRecordAsync(_factory, _data.TenantA, new ComplianceRecord(
            id, ObligationCode.Wof, new DateOnly(2025, 12, 1), new DateOnly(2026, 6, 1), null, null, null));
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 100, _yesterday);
        await _admin.AssignAsync(id, _miaDriver.Id);
        var before = Now();
        await AddRecordAsync(_driver, id, new { obligationCode = "wof", issuedOn = "2026-06-01", expiryDate = "2027-06-01" });
        var after = Now();
        await _admin.ReadAsync<VehicleResponse>($"/api/vehicles/{id}/odometer-readings", HttpMethod.Post, new { readingKm = 200 });

        // As the driver sees it, who may not read the organisation's users.
        var vehicle = await _driver.ReadAsync<VehicleResponse>($"/api/vehicles/{id}");

        var mia = new PersonResponse(_mia.Id, "Mia Tane");
        Assert.Equal([mia, null], vehicle.Records.Select(r => r.AddedBy));
        AssertBetween(before, vehicle.Records[0].AddedAt, after); // When it was entered, not its issue date.
        Assert.Equal([_data.OrgAdminA.Id, null], vehicle.OdometerReadings.Select(r => r.AddedBy?.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1_500)]
    public async Task ADriverReturnsTheirVehicleAndTheHistoryNamesBothPeople(int? readingKm)
    {
        var id = await AddVehicleAsync("RET1");
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 1_500, _yesterday);
        var before = Now();
        var assigned = await _admin.AssignAsync(id, _miaDriver.Id, _today.AddDays(-3));
        var between = Now();
        Assert.Equal((_data.OrgAdminA.Id, null, null), (assigned.AssignedBy?.Id, assigned.EndedBy, assigned.EndedAt));
        AssertBetween(before, assigned.AssignedAt, between); // When it was entered, though it started three days earlier.
        Assert.Equal(assigned.Id, (await _driver.ReadAsync<VehicleResponse>($"/api/vehicles/{id}")).MyAssignmentId);

        Assert.Equal(HttpStatusCode.NoContent, await ReturnAsync(_driver, assigned.Id, readingKm));

        Assert.Equal(HttpStatusCode.NotFound, await _driver.StatusAsync(HttpMethod.Get, $"/api/vehicles/{id}"));
        var history = Assert.Single(await _admin.ReadAsync<List<VehicleAssignmentResponse>>($"/api/vehicles/{id}/assignments"));
        Assert.Equal((_today, _data.OrgAdminA.Id, new PersonResponse(_mia.Id, "Mia Tane")), (history.EndDate, history.AssignedBy!.Id, history.EndedBy));
        Assert.Equal(assigned.AssignedAt, history.AssignedAt);
        AssertBetween(between, history.EndedAt!.Value, Now());
        Assert.Equal(history, (await _admin.DriverAsync(_miaDriver.Id)).Assignments.Single());
        var vehicle = await _admin.ReadAsync<VehicleResponse>($"/api/vehicles/{id}");
        Assert.Equal(readingKm is null ? 1 : 2, vehicle.OdometerReadings.Count);
        Assert.Equal((1_500, readingKm is null ? null : _mia.Id), (vehicle.Odometer!.ReadingKm, vehicle.Odometer.AddedBy?.Id));
        Assert.Null(vehicle.MyAssignmentId);
    }

    // The database keeps microseconds, so a stored time can be a little before the moment it was taken.
    private static void AssertBetween(DateTimeOffset from, DateTimeOffset time, DateTimeOffset to) =>
        Assert.InRange(time, from.AddMilliseconds(-1), to.AddMilliseconds(1));

    [Fact]
    public async Task AReturnIsRefusedForAnotherDriverTwiceAndWithALowerReading()
    {
        var id = await AddVehicleAsync("RET2");
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 1_500, _yesterday);
        var other = await _admin.AssignAsync(id, (await _admin.AddAsync("Other")).Id);
        var mine = await _admin.AssignAsync(id, _miaDriver.Id);

        // Another driver's, though on a vehicle she sees; and the Org Admin, who is no driver.
        Assert.Equal(HttpStatusCode.NotFound, await ReturnAsync(_driver, other.Id));
        Assert.Equal(HttpStatusCode.NotFound, await ReturnAsync(_driver, Guid.CreateVersion7()));
        Assert.Equal(HttpStatusCode.NotFound, await ReturnAsync(_admin, mine.Id));

        foreach (var wrong in new[] { 1_499, -1, 2_000_001 })
        {
            using var response = await _driver.PostAsync($"/api/vehicle-assignments/{mine.Id}/return", new { readingKm = wrong });
            await DriverCalls.AssertFieldErrorAsync(response, "readingKm");
        }

        Assert.Equal(2, await DriverCalls.OpenAssignmentsAsync(_factory, _data.TenantA));
        Assert.Equal(1, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Readings);

        Assert.Equal(HttpStatusCode.NoContent, await ReturnAsync(_driver, mine.Id));
        using var again = await _driver.PostAsync($"/api/vehicle-assignments/{mine.Id}/return", new { });
        await DriverCalls.AssertProblemTypeAsync(again, HttpStatusCode.Conflict, "urn:fleetcheck:problem:row-changed");
        Assert.Equal(1, await DriverCalls.OpenAssignmentsAsync(_factory, _data.TenantA));
    }

    [Fact]
    public async Task TwoReturnsAtTheSameMomentEndItOnceWithOneReading()
    {
        var id = await AddVehicleAsync("RET3");
        var mine = await _admin.AssignAsync(id, _miaDriver.Id);

        var statuses = await DriverCalls.WhileLockedAsync(
            postgres.ConnectionString, "vehicle", id, "vehicle", () => ReturnAsync(_driver, mine.Id, 10), () => ReturnAsync(_driver, mine.Id, 10));

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], statuses.Order());
        Assert.Equal(1, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Readings);
    }

    [Fact]
    public async Task ReturningNeedsItsOwnPermission()
    {
        var manager = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Manager", SystemRoles.FleetManager);
        var id = await AddVehicleAsync("RET4");
        var mine = await _admin.AssignAsync(id, (await _admin.LinkAsync(await _admin.AddAsync("Manager"), manager.Id)).Id);
        var calls = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, manager));

        Assert.Equal(HttpStatusCode.Forbidden, await ReturnAsync(calls, mine.Id));
        Assert.Equal(1, await DriverCalls.OpenAssignmentsAsync(_factory, _data.TenantA));
    }

    [Fact]
    public async Task AFailedWofChangesNoDueItemAndOpensOneTodoThatALaterPassCloses()
    {
        var id = await AddVehicleAsync("FAIL1");
        await AddRecordAsync(_admin, id, new { obligationCode = "wof", issuedOn = _today.AddDays(-100), expiryDate = _today.AddDays(200) });
        var before = await _admin.ReadAsync<VehicleResponse>($"/api/vehicles/{id}");

        var after = await AddRecordAsync(_admin, id, new
        {
            obligationCode = "wof",
            issuedOn = _today,
            result = "failed",
            failureReason = " Worn tyres ",
            placeName = "VTNZ Albany",
            placeAddress = "1 Main Road",
            odometerKm = 900,
        });

        Assert.Equal(before.DueItems, after.DueItems);
        Assert.Equal((before.ComplianceStatus, before.NotRoadLegal, before.NextDue), (after.ComplianceStatus, after.NotRoadLegal, after.NextDue));
        var record = after.Records[0];
        Assert.Equal(
            ("failed", "Worn tyres", "VTNZ Albany", "1 Main Road", 900, null),
            (record.Result, record.FailureReason, record.PlaceName, record.PlaceAddress, record.OdometerKm, record.ExpiryDate));
        Assert.Equal("passed", after.Records[1].Result);
        Assert.Equal((900, _data.OrgAdminA.Id), (after.Odometer!.ReadingKm, after.Odometer.AddedBy!.Id)); // Issued today, so a reading too.

        var todo = Assert.Single(await FailedTodosAsync("open"));
        Assert.Equal(("failed_inspection", "high", _today, id), (todo.Source, todo.Priority, todo.DueDate, todo.Vehicle!.Id));
        Assert.StartsWith("WoF failed on ", todo.Title, StringComparison.Ordinal);
        Assert.EndsWith(" for FAIL1", todo.Title, StringComparison.Ordinal);

        await AddRecordAsync(_admin, id, new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365), result = "passed" });

        Assert.Empty(await FailedTodosAsync("open"));
        Assert.Equal((todo.Id, null), ((await FailedTodosAsync("done")).Single().Id, (await FailedTodosAsync("done")).Single().CompletedBy));
    }

    [Fact]
    public async Task AFailedWofsTodoGoesWhenTheVehicleNowNeedsACof()
    {
        var body = VehicleTestData.VehicleBody("FAIL3");
        body["firstRegisteredNz"] = "2020-01-15";
        var vehicle = await _admin.ReadAsync<VehicleResponse>("/api/vehicles", HttpMethod.Post, body);
        var failed = await AddRecordAsync(_admin, vehicle.Id, new { obligationCode = "wof", issuedOn = _today, result = "failed", failureReason = "Brakes" });
        Assert.Single(await FailedTodosAsync("open"));

        body["use"] = "rental";
        body["rowVersion"] = failed.RowVersion;
        var changed = await _admin.ReadAsync<VehicleResponse>($"/api/vehicles/{vehicle.Id}", HttpMethod.Put, body);

        Assert.Contains("cof", changed.DueItems.Select(d => d.ObligationCode));
        Assert.Empty(await FailedTodosAsync("open"));
        Assert.Single(await FailedTodosAsync("dismissed"));
    }

    [Fact]
    public async Task TheFailedInspectionsTodoStandsBesideTheDueItemsOwn()
    {
        var id = await AddVehicleAsync("FAIL2");
        await AddRecordAsync(_admin, id, new { obligationCode = "wof", issuedOn = _today.AddDays(-300), expiryDate = _today.AddDays(5) });
        await AddRecordAsync(_admin, id, new { obligationCode = "wof", issuedOn = _today, result = "failed", failureReason = "Brakes" });

        var open = (await _admin.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items;

        Assert.Equal(["due_item", "failed_inspection"], open.Select(t => t.Source).Order());
    }

    [Fact]
    public async Task AReadingOnThePaperIsAReadingOnlyWhenIssuedTodayAndThenNotLowerThanTheLatest()
    {
        var id = await AddVehicleAsync("PAPER1");
        await VehicleTestData.AddReadingAsync(_factory, _data.TenantA, id, 1_500, _yesterday);

        var earlier = await AddRecordAsync(_admin, id, new { obligationCode = "wof", issuedOn = _today.AddDays(-1), expiryDate = _today.AddDays(300), odometerKm = 1_400 });
        Assert.Equal((1_400, 1), (earlier.Records[0].OdometerKm, earlier.OdometerReadings.Count));

        using var lower = await _admin.PostAsync(
            $"/api/vehicles/{id}/records", new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(300), odometerKm = 1_400 });
        await DriverCalls.AssertFieldErrorAsync(lower, "odometerKm");
        var stored = await VehicleTestData.LoadAsync(_factory, _data.TenantA, id);
        Assert.Equal((1, 1), (stored.Records, stored.Readings));
    }

    public static TheoryData<string, string, string?, string?, string?> WrongResults => new()
    {
        { "result", "rego", null, "failed", "Why" },
        { "result", "wof", "2027-06-01", "maybe", null },
        { "expiryDate", "wof", "2027-06-01", "failed", "Why" },
        { "failureReason", "wof", null, "failed", null },
        { "failureReason", "cof", null, "failed", "  " },
        { "failureReason", "wof", null, "failed", new string('x', 1_001) },
        { "failureReason", "wof", "2027-06-01", "passed", "Why" },
        { "failureReason", "wof", "2027-06-01", null, "Why" },
    };

    [Theory]
    [MemberData(nameof(WrongResults))]
    public async Task AWrongResultIs400OnItsField(string field, string code, string? expiryDate, string? result, string? failureReason)
    {
        var id = await AddVehicleAsync("BAD1");

        using var response = await _admin.PostAsync(
            $"/api/vehicles/{id}/records", new { obligationCode = code, issuedOn = "2026-06-01", expiryDate, result, failureReason });

        await DriverCalls.AssertFieldErrorAsync(response, field);
        Assert.Equal(0, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, id)).Records);
    }

    [Fact]
    public async Task AFailedRucAndATooLongPlaceAre400()
    {
        var id = await AddVehicleAsync("BAD2");
        using var ruc = await _admin.PostAsync(
            $"/api/vehicles/{id}/records", new { obligationCode = "ruc", issuedOn = "2026-06-01", endOdometerKm = 10, result = "failed", failureReason = "Why" });
        using var name = await _admin.PostAsync(
            $"/api/vehicles/{id}/records", new { obligationCode = "wof", issuedOn = "2026-06-01", expiryDate = "2027-06-01", placeName = new string('x', 101) });
        using var address = await _admin.PostAsync(
            $"/api/vehicles/{id}/records", new { obligationCode = "wof", issuedOn = "2026-06-01", expiryDate = "2027-06-01", placeAddress = new string('x', 201) });

        await DriverCalls.AssertFieldErrorAsync(ruc, "result");
        await DriverCalls.AssertFieldErrorAsync(name, "placeName");
        await DriverCalls.AssertFieldErrorAsync(address, "placeAddress");
    }

    private Task<Guid> AddVehicleAsync(string plate) => VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, plate);

    private static Task<VehicleResponse> AddRecordAsync(DriverCalls calls, Guid vehicleId, object record) =>
        calls.ReadAsync<VehicleResponse>($"/api/vehicles/{vehicleId}/records", HttpMethod.Post, record);

    private static Task<HttpStatusCode> ReturnAsync(DriverCalls calls, Guid assignmentId, int? readingKm = null) =>
        calls.StatusAsync(HttpMethod.Post, $"/api/vehicle-assignments/{assignmentId}/return", new { readingKm });

    private async Task<List<TodoResponse>> FailedTodosAsync(string status) =>
        [.. (await _admin.ReadAsync<PagedResponse<TodoResponse>>($"/api/todos?status={status}")).Items.Where(t => t.Source == "failed_inspection")];
}
