using System.Net;
using System.Text.Json;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Drivers;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Logs;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.LogEntries;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 2, criteria 1 to 7, and the refusal of a failed inspection dated in
/// the future. Criterion 8 is in <c>TenantIsolation/LogEntryTenantTests</c>.
/// </summary>
public sealed class LogEntryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _entries = "/api/log-entries";

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private TestAccount _mia = null!; // As above: a user of A with the Driver role only.
    private DriverCalls _driver = null!; // As above: Mia.
    private VehicleAssignmentResponse _assignment = null!; // As above: of the vehicle below to Mia.
    private Guid _vehicle;
    private DateOnly _today;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _data.OrgAdminA));
        _mia = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Mia Tane", SystemRoles.Driver);
        _vehicle = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LOG1");
        _assignment = await _admin.AssignAsync(_vehicle, (await _admin.LinkAsync(await _admin.AddAsync("Mia"), _mia.Id)).Id);
        _driver = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, _mia));
        _today = DriverCalls.Today(_factory);
    }

    // The API's clock.
    private DateTimeOffset Now() => _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    public static TheoryData<string, string> EachType => new()
    {
        { "fuel", """{"amount":90.5,"gstAmount":11.8,"litres":40.123,"isFullTank":true,"paymentMethod":"personal"}""" },
        { "charging", """{"amount":0,"kwh":30,"chargingPlace":"work"}""" },
        { "service", """{"description":"Oil","nextServiceDate":"2099-01-01","nextServiceKm":120000}""" },
        { "repair", """{"amount":300,"description":"Brakes"}""" },
        { "tyres", """{"amount":800,"description":"Two front tyres"}""" },
        { "tolls", """{"amount":2.4}""" },
        { "parking", """{"amount":12}""" },
        { "insurance", """{"amount":900}""" },
        { "cleaning", """{"amount":25}""" },
        { "other", """{"title":"Floor mats"}""" },
    };

    [Theory]
    [MemberData(nameof(EachType))]
    public async Task EachTypeSavesWithItsOwnFields(string type, string fields)
    {
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(fields)!;
        var before = Now();
        var entry = await AddAsync(_driver, type, body);

        Assert.InRange(entry.AddedAt, before.AddMilliseconds(-1), Now().AddMilliseconds(1)); // Stored to the microsecond.
        var stored = JsonSerializer.SerializeToElement(entry, JsonSerializerOptions.Web);
        Assert.All(body, f => Assert.True(JsonElement.DeepEquals((JsonElement)f.Value!, stored.GetProperty(f.Key)), f.Key));
        Assert.Equal(
            (type, _today, "NZD", new PersonResponse(_mia.Id, "Mia Tane"), "LOG1", true),
            (entry.Type, entry.Date, entry.Currency, entry.AddedBy, entry.Vehicle.Plate, entry.CanChange));
        Assert.Equivalent(entry, Assert.Single((await ListAsync(_driver)).Items), strict: true);
    }

    [Theory]
    [InlineData("fuel", """{"amount":90}""", "litres")]
    [InlineData("fuel", """{"amount":90,"litres":40,"kwh":3}""", "kwh")]
    [InlineData("charging", """{"kwh":30}""", "amount")]
    [InlineData("tolls", """{}""", "amount")]
    [InlineData("tolls", """{"amount":5,"gstAmount":6}""", "gstAmount")]
    [InlineData("tolls", """{"amount":5,"paymentMethod":"cash"}""", "paymentMethod")]
    [InlineData("tolls", """{"amount":5,"date":"2099-01-01"}""", "date")]
    [InlineData("tolls", """{"amount":5,"date":null}""", "date")]
    [InlineData("charging", """{"amount":5,"kwh":30,"chargingPlace":"moon"}""", "chargingPlace")]
    [InlineData("repair", """{"description":"Brakes","nextServiceKm":10}""", "nextServiceKm")]
    [InlineData("other", """{"amount":5}""", "title")]
    [InlineData("compliance", """{"amount":5}""", "type")]
    [InlineData("rent", """{"amount":5}""", "type")]
    public async Task AWrongFieldIs400OnThatFieldAndNothingIsSaved(string type, string fields, string wrong)
    {
        using var response = await _driver.PostAsync(_entries, Body(type, JsonSerializer.Deserialize<Dictionary<string, object?>>(fields)!));

        await DriverCalls.AssertFieldErrorAsync(response, wrong);
        Assert.Equal(0, (await ListAsync(_admin)).Total);
    }

    [Fact]
    public async Task AReadingOfTodayIsAddedAndALowerOneRefusedWithTheEntry()
    {
        await AddAsync(_driver, "tolls", new() { ["amount"] = 5, ["odometerKm"] = 1_500 });
        var vehicle = await VehicleAsync(_driver);
        Assert.Equal((1_500, _mia.Id), (vehicle.Odometer!.ReadingKm, vehicle.Odometer.AddedBy!.Id));

        using var lower = await _driver.PostAsync(_entries, Body("tolls", new() { ["amount"] = 5, ["odometerKm"] = 1_499 }));
        await DriverCalls.AssertFieldErrorAsync(lower, "odometerKm");
        Assert.Equal(1, (await ListAsync(_driver)).Total);

        // Of an earlier day it stays on the entry.
        var earlier = await AddAsync(_driver, "tolls", new() { ["amount"] = 5, ["odometerKm"] = 1_400, ["date"] = _today.AddDays(-1) });
        Assert.Equal(1_400, earlier.OdometerKm);
        Assert.Single((await VehicleAsync(_driver)).OdometerReadings);
    }

    [Fact]
    public async Task ARecordWithAnAmountMakesOneEntryThatIsCountedOnce()
    {
        var vehicle = await RecordAsync(_driver, new
        {
            obligationCode = "wof",
            issuedOn = _today,
            expiryDate = _today.AddDays(365),
            placeName = "VTNZ Albany",
            odometerKm = 2_000,
            amount = 79.5,
            gstAmount = 10.37,
            paymentMethod = "personal",
        });

        Assert.Equal((79.5m, "NZD"), (vehicle.Records.Single().Amount, vehicle.Records.Single().Currency));
        Assert.Single(vehicle.OdometerReadings);
        var list = await ListAsync(_admin);
        var entry = Assert.Single(list.Items);
        Assert.Equal(79.5m, list.TotalAmount);
        Assert.Equal(
            ("compliance", "wof", _today, "VTNZ Albany", 2_000, 10.37m, "personal"),
            (entry.Type, entry.ObligationCode, entry.Date, entry.Supplier, entry.OdometerKm, entry.GstAmount, entry.PaymentMethod));

        // Its amount can be put right, and its date, which is the record's, cannot.
        using var moved = await ChangeAsync(_admin, entry, new() { ["amount"] = 80, ["date"] = _today.AddDays(-1) });
        await DriverCalls.AssertFieldErrorAsync(moved, "date");
        using var changed = await ChangeAsync(_admin, entry, new() { ["amount"] = 80 });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(80m, (await VehicleAsync(_admin)).Records.Single().Amount);
    }

    [Fact]
    public async Task ARemovedCostIsAddedAgainToTheSameRecordAndCountedOnce()
    {
        var record = (await RecordAsync(_driver, new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365), placeName = "VTNZ", odometerKm = 2_000, amount = 70 })).Records.Single();
        Assert.False(record.CanAddCost);
        Assert.Equal(HttpStatusCode.Conflict, await AddCostAsync(_driver, record.Id, new { amount = 75 }));
        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(_driver, (await ListAsync(_driver)).Items.Single(), change: false));
        var without = (await VehicleAsync(_driver)).Records.Single();
        Assert.Equal((null, true), (without.Amount, without.CanAddCost));

        var vehicle = await _driver.ReadAsync<VehicleResponse>(
            $"/api/vehicles/{_vehicle}/records/{record.Id}/cost", HttpMethod.Post, new { amount = 75, gstAmount = 9.78, paymentMethod = "personal" });

        Assert.Equal((75m, false), (vehicle.Records.Single().Amount, vehicle.Records.Single().CanAddCost));
        Assert.Single(vehicle.OdometerReadings); // The record's; its cost adds none.
        var list = await ListAsync(_admin);
        var entry = Assert.Single(list.Items);
        Assert.Equal(
            (75m, "compliance", "wof", _today, "VTNZ", 2_000, 9.78m, "personal", _mia.Id),
            (list.TotalAmount, entry.Type, entry.ObligationCode, entry.Date, entry.Supplier, entry.OdometerKm, entry.GstAmount, entry.PaymentMethod, entry.AddedBy!.Id));
    }

    [Fact]
    public async Task ACostIsAddedToARecordOnlyByWhoMayAndWithinTheRules()
    {
        await RecordAsync(_admin, new { obligationCode = "rego", issuedOn = _today.AddDays(1), expiryDate = _today.AddDays(365) });
        var records = (await RecordAsync(_admin, new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365) })).Records;
        var (future, record) = (records.Single(r => r.ObligationCode == "rego"), records.Single(r => r.ObligationCode == "wof"));
        Assert.Equal((false, true), (future.CanAddCost, record.CanAddCost));
        var cost = new { amount = 70 };

        using var dated = await _admin.PostAsync(CostPath(future.Id), cost);
        await DriverCalls.AssertFieldErrorAsync(dated, "amount");
        foreach (var (body, field) in new (object, string)[] { (new { }, "amount"), (new { amount = 0 }, "amount"), (new { amount = 5, gstAmount = 6 }, "gstAmount"), (new { amount = 5, paymentMethod = "cash" }, "paymentMethod") })
        {
            using var wrong = await _admin.PostAsync(CostPath(record.Id), body);
            await DriverCalls.AssertFieldErrorAsync(wrong, field);
        }

        // The vehicle is not assigned to the Organisation User; the mechanic writes no costs.
        foreach (var role in new[] { SystemRoles.OrgUser, "maintenance_only" })
        {
            var other = await SignInAsync(role);
            Assert.All((await VehicleAsync(other)).Records, r => Assert.False(r.CanAddCost));
            Assert.Equal(HttpStatusCode.Forbidden, await AddCostAsync(other, record.Id, cost));
        }

        // A record of another vehicle is not found under this one.
        var second = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LOG2");
        Assert.Equal(HttpStatusCode.NotFound, await _admin.StatusAsync(HttpMethod.Post, $"/api/vehicles/{second}/records/{record.Id}/cost", cost));
        Assert.Equal(0, (await ListAsync(_admin)).Total);

        // A driver does not see what a colleague paid, but neither are they offered to pay it again.
        Assert.Equal(HttpStatusCode.Created, await AddCostAsync(_admin, record.Id, cost));
        var seen = (await VehicleAsync(_driver)).Records.Single(r => r.Id == record.Id);
        Assert.Equal((null, false), (seen.Amount, seen.CanAddCost));
        Assert.Equal(HttpStatusCode.Conflict, await AddCostAsync(_driver, record.Id, cost));
    }

    [Fact]
    public async Task OfTwoCostsAddedAtOnceOneIsKept()
    {
        var record = (await RecordAsync(_admin, new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365) })).Records.Single();

        var answers = await DriverCalls.WhileLockedAsync(
            postgres.ConnectionString, "vehicle", _vehicle, "vehicle", () => AddCostAsync(_admin, record.Id, new { amount = 70 }), () => AddCostAsync(_driver, record.Id, new { amount = 80 }));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], answers);
        Assert.Equal(70m, (await ListAsync(_admin)).TotalAmount);
    }

    [Fact]
    public async Task ARecordWithNoAmountMakesNoEntryAndGstAloneIsRefused()
    {
        await RecordAsync(_driver, new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365) });
        Assert.Equal(0, (await ListAsync(_admin)).Total);

        using var gst = await _driver.PostAsync(
            $"/api/vehicles/{_vehicle}/records", new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365), gstAmount = 3 });
        await DriverCalls.AssertFieldErrorAsync(gst, "gstAmount");
    }

    [Fact]
    public async Task AFailedInspectionOrACostInTheFutureIsRefusedAndAPassIsNot()
    {
        var tomorrow = _today.AddDays(1);
        var path = $"/api/vehicles/{_vehicle}/records";
        using var failed = await _admin.PostAsync(path, new { obligationCode = "wof", issuedOn = tomorrow, result = "failed", failureReason = "Brakes" });
        using var cost = await _admin.PostAsync(path, new { obligationCode = "wof", issuedOn = tomorrow, expiryDate = _today.AddDays(300), amount = 70 });

        await DriverCalls.AssertFieldErrorAsync(failed, "issuedOn");
        await DriverCalls.AssertFieldErrorAsync(cost, "issuedOn");
        Assert.Equal(0, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, _vehicle)).Records);
        await RecordAsync(_admin, new { obligationCode = "wof", issuedOn = tomorrow, expiryDate = _today.AddDays(300) });
        await RecordAsync(_admin, new { obligationCode = "wof", issuedOn = _today, result = "failed", failureReason = "Brakes" });
    }

    [Fact]
    public async Task ADriverSeesTheirOwnEntriesOnlyAndAFleetManagerSeesBoth()
    {
        var manager = await SignInAsync(SystemRoles.FleetManager);
        var mine = await AddAsync(_driver, "tolls", new() { ["amount"] = 5 });
        var theirs = await AddAsync(manager, "repair", new() { ["amount"] = 300, ["description"] = "Brakes", ["paymentMethod"] = "personal" });
        await RecordAsync(manager, new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365), amount = 70 });

        var seen = await ListAsync(_driver);
        Assert.Equal((1, 5m, mine.Id), (seen.Total, seen.TotalAmount, seen.Items.Single().Id));
        Assert.Null((await VehicleAsync(_driver)).Records.Single().Amount);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_driver, theirs, change: true));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_driver, theirs, change: false));

        var all = await ListAsync(manager);
        Assert.Equal((3, 375m), (all.Total, all.TotalAmount));
        Assert.All(all.Items, e => Assert.True(e.CanChange));
    }

    [Fact]
    public async Task TheFiltersTheSortAndTheTotalAgree()
    {
        var other = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LOG2");
        await AddAsync(_admin, "tolls", new() { ["amount"] = 5, ["date"] = _today.AddDays(-10) });
        await AddAsync(_admin, "fuel", new() { ["amount"] = 90, ["litres"] = 40, ["paymentMethod"] = "personal" });
        await AddAsync(_admin, "repair", new() { ["amount"] = 300, ["description"] = "Brakes", ["date"] = _today.AddDays(-5) });
        await AddAsync(_admin, "service", new() { ["description"] = "Warranty", ["date"] = _today.AddDays(-5) });
        await AddAsync(_admin, "parking", new() { ["amount"] = 12, ["vehicleId"] = other });

        async Task Expect(string query, decimal total, params string[] types)
        {
            var list = await ListAsync(_admin, query);
            Assert.Equal((types.Length, total), (list.Total, list.TotalAmount));
            Assert.Equal(types, list.Items.Select(e => e.Type));
        }

        await Expect("", 407, "parking", "fuel", "service", "repair", "tolls");
        await Expect("?menu=costs", 407, "parking", "fuel", "repair", "tolls"); // Also maintenance that cost something.
        await Expect("?menu=maintenance", 300, "service", "repair");
        await Expect($"?vehicleId={other}", 12, "parking");
        await Expect("?type=fuel", 90, "fuel");
        await Expect("?paymentMethod=personal", 90, "fuel");
        await Expect($"?from={_today.AddDays(-10):O}&to={_today.AddDays(-5):O}", 305, "service", "repair", "tolls");
        await Expect("?sort=amount", 407, "tolls", "parking", "fuel", "repair", "service");
        await Expect("?sort=-amount", 407, "repair", "fuel", "parking", "tolls", "service");

        var page = await ListAsync(_admin, "?page=2&pageSize=2");
        Assert.Equal((5, 407m, 2), (page.Total, page.TotalAmount, page.Items.Count)); // The total is not the page's.
        foreach (var wrong in new[] { "type=rent", "menu=all", "sort=plate", "pageSize=101", "page=0", "from=2026-02-01&to=2026-01-01" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, await _admin.StatusAsync(HttpMethod.Get, $"{_entries}?{wrong}"));
        }
    }

    [Fact]
    public async Task TheTypeDecidesThePermission()
    {
        var mechanic = await SignInAsync("maintenance_only");
        var service = await AddAsync(_admin, "service", new() { ["amount"] = 200, ["description"] = "Oil" });
        var tolls = await AddAsync(_admin, "tolls", new() { ["amount"] = 5 });

        Assert.Equal([service.Id], (await ListAsync(mechanic)).Items.Select(e => e.Id));
        Assert.Equal(200m, (await ListAsync(mechanic)).TotalAmount);
        Assert.Equal(HttpStatusCode.Forbidden, await mechanic.StatusAsync(HttpMethod.Get, $"{_entries}?menu=costs"));
        Assert.Equal(HttpStatusCode.Forbidden, await mechanic.StatusAsync(HttpMethod.Get, $"{_entries}?type=fuel"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(mechanic, tolls, change: true));
        Assert.Equal(HttpStatusCode.Forbidden, await mechanic.StatusAsync(HttpMethod.Post, _entries, Body("tolls", new() { ["amount"] = 5 })));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(mechanic, service, change: true));
        Assert.Equal(HttpStatusCode.Forbidden, await mechanic.StatusAsync(
            HttpMethod.Post, $"/api/vehicles/{_vehicle}/records", new { obligationCode = "wof", issuedOn = _today, expiryDate = _today.AddDays(365), amount = 70 }));
        Assert.Equal(0, (await VehicleTestData.LoadAsync(_factory, _data.TenantA, _vehicle)).Records);

        // May read both kinds and write neither.
        var auditor = await SignInAsync(SystemRoles.ComplianceAuditor);
        Assert.All((await ListAsync(auditor)).Items, e => Assert.False(e.CanChange));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(auditor, service, change: false));
    }

    [Fact]
    public async Task WithoutVehicleWriteAnEntryIsAddedOnlyToAnAssignedVehicleAndOnlyOnesOwnIsChanged()
    {
        // The Organisation User sees every vehicle and entry, and may add to assigned vehicles only.
        var user = await SignInAsync(SystemRoles.OrgUser);
        var mine = await AddAsync(_driver, "tolls", new() { ["amount"] = 5 });

        Assert.Equal(HttpStatusCode.Forbidden, await user.StatusAsync(HttpMethod.Post, _entries, Body("tolls", new() { ["amount"] = 5 })));
        Assert.False((await ListAsync(user)).Items.Single().CanChange);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(user, mine, change: true));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(user, mine, change: false));
        Assert.Equal(mine.RowVersion, (await ListAsync(_driver)).Items.Single().RowVersion);
    }

    [Fact]
    public async Task ADriverChangesTheirOwnEntryFor7DaysWhileTheVehicleIsAssigned()
    {
        var entry = await AddAsync(_driver, "tolls", new() { ["amount"] = 5 });
        await MoveCreatedAtAsync(entry.Id, "7 days - 1 minute");
        entry = (await ListAsync(_driver)).Items.Single();
        Assert.True(entry.CanChange);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_driver, entry, change: true));

        await MoveCreatedAtAsync(entry.Id, "2 minutes");
        entry = (await ListAsync(_driver)).Items.Single();
        Assert.False(entry.CanChange);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_driver, entry, change: true));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_driver, entry, change: false));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(_admin, entry, change: true));

        var recent = await AddAsync(_driver, "parking", new() { ["amount"] = 5 });
        Assert.Equal(HttpStatusCode.NoContent, await _driver.StatusAsync(HttpMethod.Post, $"/api/vehicle-assignments/{_assignment.Id}/return", new { }));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_driver, recent, change: true));
        Assert.Equal(0, (await ListAsync(_driver)).Total);
    }

    [Fact]
    public async Task SomeoneWhoStillSeesTheVehicleAfterTheirAssignmentEndsChangesTheirEntryNoMore()
    {
        // The Organisation User sees every vehicle, so only the assignment stands in the way.
        var oscar = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Oscar", SystemRoles.OrgUser);
        var user = new DriverCalls(_client, await AuthTestData.SignInAsync(_client, oscar));
        var assignment = await _admin.AssignAsync(_vehicle, (await _admin.LinkAsync(await _admin.AddAsync("Oscar"), oscar.Id)).Id);
        var entry = await AddAsync(user, "tolls", new() { ["amount"] = 5 });
        Assert.True(entry.CanChange);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, entry, change: true));

        await _admin.EndAsync(assignment.Id);

        var after = Assert.Single((await ListAsync(user)).Items);
        Assert.False(after.CanChange);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(user, after, change: true));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(user, after, change: false));
        Assert.Equivalent(after, Assert.Single((await ListAsync(user)).Items), strict: true);
    }

    [Fact]
    public async Task AChangeNeedsTheVersionReadAndTheFieldsOfTheType()
    {
        var entry = await AddAsync(_admin, "tolls", new() { ["amount"] = 5, ["odometerKm"] = 100 });

        using var wrong = await ChangeAsync(_admin, entry, new() { ["amount"] = 5, ["litres"] = 3 });
        await DriverCalls.AssertFieldErrorAsync(wrong, "litres");
        using var future = await ChangeAsync(_admin, entry, new() { ["amount"] = 5, ["date"] = _today.AddDays(1) });
        await DriverCalls.AssertFieldErrorAsync(future, "date");

        using var changed = await ChangeAsync(_admin, entry, new() { ["amount"] = 6, ["odometerKm"] = 900 });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(100, (await VehicleAsync(_admin)).Odometer!.ReadingKm); // A change touches no reading.
        Assert.Equal(6m, (await ListAsync(_admin)).TotalAmount);

        using var stale = await ChangeAsync(_admin, entry, new() { ["amount"] = 7 });
        await DriverCalls.AssertProblemTypeAsync(stale, HttpStatusCode.Conflict, "urn:fleetcheck:problem:row-changed");
        Assert.Equal(HttpStatusCode.Conflict, await StatusAsync(_admin, entry, change: false));
    }

    [Fact]
    public async Task ARemovedEntryLeavesTheListsAndTheTotalAndStaysInTheDatabaseAndTheAuditLog()
    {
        var entry = await AddAsync(_driver, "tolls", new() { ["amount"] = 5, ["odometerKm"] = 100 });

        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(_driver, entry, change: false));

        var list = await ListAsync(_admin);
        Assert.Equal((0, 0m), (list.Total, list.TotalAmount));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(_driver, entry, change: false));
        Assert.Equal(100, (await VehicleAsync(_driver)).Odometer!.ReadingKm);
        Assert.Equal("Removed", await ScalarAsync("SELECT status FROM log_entry WHERE id = @id", entry.Id));
        var audit = await AuditRows.OfEntityAsync(postgres.ConnectionString, entry.Id);
        Assert.Equal(2, audit.Count);
        Assert.Contains(audit, a => a.Fields.Any(f => f.NewValue == "Removed"));
    }

    [Fact]
    public async Task ANextServiceOpensOneTodoThatANewerServiceClosesAndTheStatusStaysAsItWas()
    {
        var before = await VehicleAsync(_admin);
        await AddAsync(_admin, "service", new() { ["description"] = "Oil", ["odometerKm"] = 119_000, ["nextServiceKm"] = 120_001, ["nextServiceDate"] = _today.AddDays(31) });
        Assert.Empty(await ServiceTodosAsync("open"));

        // Another kilometre: 1,000 left.
        await _admin.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}/odometer-readings", HttpMethod.Post, new { readingKm = 119_001 });
        var todo = Assert.Single(await ServiceTodosAsync("open"));
        Assert.Equal(("Service due at 120,001 km for LOG1", "normal"), (todo.Title, todo.Priority));
        var during = await VehicleAsync(_driver);
        Assert.Equal((_today.AddDays(31), 120_001), (during.NextServiceDate, during.NextServiceKm)); // Not her entry, but her vehicle.
        Assert.Equal((before.ComplianceStatus, before.NotRoadLegal, before.NextDue), (during.ComplianceStatus, during.NotRoadLegal, during.NextDue));
        Assert.Equal(before.DueItems, during.DueItems);

        // Recalculated twice over: still one.
        await _admin.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}/odometer-readings", HttpMethod.Post, new { readingKm = 120_001 });
        Assert.Equal((todo.Id, "high"), ((await ServiceTodosAsync("open")).Single().Id, (await ServiceTodosAsync("open")).Single().Priority));

        var newer = await AddAsync(_driver, "service", new() { ["description"] = "Oil", ["nextServiceDate"] = _today.AddDays(30) });
        Assert.Equal([todo.Id], (await ServiceTodosAsync("done")).Select(t => t.Id));
        var next = Assert.Single(await ServiceTodosAsync("open"));
        Assert.StartsWith("Service due ", next.Title, StringComparison.Ordinal);
        Assert.Equal(_today.AddDays(30), next.DueDate);

        // The newer one was a mistake: the first is the latest again, with its own to-do.
        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(_driver, newer, change: false));
        Assert.Equal("Service due at 120,001 km for LOG1", (await ServiceTodosAsync("open")).Single().Title);
    }

    private Dictionary<string, object?> Body(string type, Dictionary<string, object?> fields)
    {
        var body = new Dictionary<string, object?> { ["vehicleId"] = _vehicle, ["type"] = type, ["date"] = _today };
        foreach (var (name, value) in fields)
        {
            body[name] = value;
        }

        return body;
    }

    private Task<LogEntryResponse> AddAsync(DriverCalls calls, string type, Dictionary<string, object?> fields) =>
        calls.ReadAsync<LogEntryResponse>(_entries, HttpMethod.Post, Body(type, fields));

    private static Task<LogEntryListResponse> ListAsync(DriverCalls calls, string query = "") => calls.ReadAsync<LogEntryListResponse>(_entries + query);

    private static Task<HttpResponseMessage> ChangeAsync(DriverCalls calls, LogEntryResponse entry, Dictionary<string, object?> fields) =>
        calls.SendAsync(HttpMethod.Put, $"{_entries}/{entry.Id}", new Dictionary<string, object?>(fields)
        {
            ["date"] = fields.GetValueOrDefault("date") ?? entry.Date,
            ["rowVersion"] = entry.RowVersion,
        });

    /// <summary>The entry sent back as it is, or removed, with the version read.</summary>
    private static Task<HttpStatusCode> StatusAsync(DriverCalls calls, LogEntryResponse entry, bool change) =>
        change
            ? calls.StatusAsync(HttpMethod.Put, $"{_entries}/{entry.Id}", entry)
            : calls.StatusAsync(HttpMethod.Post, $"{_entries}/{entry.Id}/remove", new { entry.RowVersion });

    private Task<VehicleResponse> VehicleAsync(DriverCalls calls) => calls.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}");

    private string CostPath(Guid recordId) => $"/api/vehicles/{_vehicle}/records/{recordId}/cost";

    private Task<HttpStatusCode> AddCostAsync(DriverCalls calls, Guid recordId, object cost) => calls.StatusAsync(HttpMethod.Post, CostPath(recordId), cost);

    private Task<VehicleResponse> RecordAsync(DriverCalls calls, object record) =>
        calls.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}/records", HttpMethod.Post, record);

    private async Task<List<TodoResponse>> ServiceTodosAsync(string status) =>
        [.. (await _admin.ReadAsync<PagedResponse<TodoResponse>>($"/api/todos?status={status}")).Items.Where(t => t.Source == "service")];

    /// <summary>Signed in as a new user with the role; <c>maintenance_only</c> is a Fleet Manager's role without the costs.</summary>
    private async Task<DriverCalls> SignInAsync(string role)
    {
        if (role == "maintenance_only")
        {
            await ExecuteAsync(
                """
                DELETE FROM organisation_role_permission g USING organisation_role r, permission p
                WHERE r.id = g.organisation_role_id AND p.id = g.permission_id AND r.tenant_id = @id AND r.code = 'fleet_manager' AND p.code LIKE 'cost:%'
                """,
                _data.TenantA);
            role = SystemRoles.FleetManager;
        }

        return new DriverCalls(_client, await AuthTestData.SignInAsync(_client, await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, role, role)));
    }

    private Task MoveCreatedAtAsync(Guid id, string back) =>
        ExecuteAsync($"UPDATE log_entry SET created_at = created_at - interval '{back.Replace(" - ", " -", StringComparison.Ordinal)}' WHERE id = @id", id);

    private async Task ExecuteAsync(string sql, Guid id) => await ScalarAsync(sql, id);

    private async Task<object?> ScalarAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync();
    }
}
