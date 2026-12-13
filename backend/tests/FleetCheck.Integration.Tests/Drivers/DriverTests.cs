using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;
using Npgsql;

namespace FleetCheck.Integration.Tests.Drivers;

/// <summary>
/// specs/vehicles.md, "Drivers and assignments" (FR-V4, FR-U3), criteria 1 to 6; criterion 7 is in
/// <c>TenantIsolation/DriverTenantTests</c>. Each test has its own two organisations (<see cref="AuthTestData"/>).
/// </summary>
public sealed class DriverTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _rowChanged = "urn:fleetcheck:problem:row-changed";
    private const string _alreadyAssigned = "urn:fleetcheck:problem:already-assigned";

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private DateOnly _today;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = await AsAsync(_data.OrgAdminA);
        _today = DriverCalls.Today(_factory);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task AnOrgAdminAddsADriverLinksAUserAndAssignsAVehicleAndTheHistoryStays()
    {
        using var created = await _admin.PostAsync("/api/drivers", new { name = "  Mia Tane " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var driver = (await created.Content.ReadFromJsonAsync<DriverDetailResponse>())!;
        Assert.Equal($"/api/drivers/{driver.Id}", created.Headers.Location!.AbsolutePath);
        Assert.Equal(("Mia Tane", "active", null, 0), (driver.Name, driver.Status, driver.User, driver.CurrentVehicleCount));

        driver = await _admin.LinkAsync(driver, _data.OrgUserA.Id);
        Assert.Equal(_data.OrgUserA.Id, driver.User!.Id);

        var vehicle = await AddVehicleAsync("DRV1");
        using var assigned = await _admin.PostAsync("/api/vehicle-assignments", new { vehicleId = vehicle, driverId = driver.Id });
        Assert.Equal(HttpStatusCode.Created, assigned.StatusCode);
        Assert.Equal($"/api/vehicles/{vehicle}/assignments", assigned.Headers.Location!.AbsolutePath);
        var assignment = (await assigned.Content.ReadFromJsonAsync<VehicleAssignmentResponse>())!;
        Assert.Equal(("DRV1", "Mia Tane", _today, null), (assignment.Vehicle.Plate, assignment.Driver.Name, assignment.StartDate, assignment.EndDate));

        var now = await _admin.DriverAsync(driver.Id);
        Assert.Equal([assignment], now.Assignments);
        Assert.Equal(1, now.CurrentVehicleCount);
        Assert.Equal([assignment], await HistoryAsync(vehicle));
        Assert.Equal([new AssignedDriverResponse(driver.Id, "Mia Tane")], (await VehicleAsync(_admin, vehicle)).AssignedDrivers);

        var ended = await _admin.EndAsync(assignment.Id);
        Assert.Equal(_today, ended.EndDate);
        Assert.Equal([ended], (await _admin.DriverAsync(driver.Id)).Assignments);
        Assert.Equal([ended], await HistoryAsync(vehicle));
        Assert.Empty((await VehicleAsync(_admin, vehicle)).AssignedDrivers);
    }

    [Fact]
    public async Task TheListFindsDriversByNameInItsOrderAndArchivedOnesOnlyWhenAskedFor()
    {
        foreach (var name in new[] { "Cara", "Ab_el", "Dabxel", "Baxter" })
        {
            await _admin.AddAsync(name);
        }

        var gone = await _admin.AddAsync("Elsa");
        await _admin.ReadAsync<DriverDetailResponse>($"/api/drivers/{gone.Id}/archive", HttpMethod.Post, new { rowVersion = gone.RowVersion });

        Assert.Equal(["Ab_el", "Baxter", "Cara", "Dabxel"], await NamesAsync(""));
        Assert.Equal(["Dabxel", "Cara", "Baxter", "Ab_el"], await NamesAsync("?sort=-name"));
        Assert.Equal(["Ab_el"], await NamesAsync("?search=B_E")); // Any case, and _ is not a wildcard.
        Assert.Equal(["Elsa"], await NamesAsync("?status=archived"));
        var page = await _admin.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers?page=2&pageSize=3");
        Assert.Equal((4, 1), (page.Total, page.Items.Count));
    }

    [Theory]
    [InlineData("status=gone", "status")]
    [InlineData("sort=user", "sort")]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task AWrongListQueryIs400OnItsField(string query, string field)
    {
        using var response = await _admin.SendAsync(HttpMethod.Get, $"/api/drivers?{query}");
        await DriverCalls.AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task ANameIsCheckedAndAStaleVersionIs409OnEveryWrite()
    {
        foreach (var name in new[] { null, " ", new string('n', 101), "a\u0000b" })
        {
            using var refused = await _admin.PostAsync("/api/drivers", new { name });
            await DriverCalls.AssertFieldErrorAsync(refused, "name");
        }

        var driver = await _admin.AddAsync("Before");
        var renamed = await _admin.ReadAsync<DriverDetailResponse>($"/api/drivers/{driver.Id}", HttpMethod.Put, new { name = "After", rowVersion = driver.RowVersion });
        Assert.Equal("After", renamed.Name);

        foreach (var (method, suffix, body) in new (HttpMethod, string, object)[]
        {
            (HttpMethod.Put, "", new { name = "Late", rowVersion = driver.RowVersion }),
            (HttpMethod.Put, "/user", new { userId = _data.OrgUserA.Id, rowVersion = driver.RowVersion }),
            (HttpMethod.Post, "/archive", new { rowVersion = driver.RowVersion }),
            (HttpMethod.Post, "/restore", new { rowVersion = driver.RowVersion }),
        })
        {
            using var stale = await _admin.SendAsync(method, $"/api/drivers/{driver.Id}{suffix}", body);
            await DriverCalls.AssertProblemTypeAsync(stale, HttpStatusCode.Conflict, _rowChanged);
        }

        using var none = await _admin.PostAsync($"/api/drivers/{driver.Id}/archive", new { });
        await DriverCalls.AssertFieldErrorAsync(none, "rowVersion");
        Assert.Equal(("After", "active"), ((await _admin.DriverAsync(driver.Id)).Name, (await _admin.DriverAsync(driver.Id)).Status));
    }

    [Fact]
    public async Task AUserIsLinkedToOneDriverOnlyAndUnlinkingFreesThem()
    {
        var first = await _admin.LinkAsync(await _admin.AddAsync("First"), _data.OrgUserA.Id);
        var second = await _admin.AddAsync("Second");

        using var taken = await _admin.SendAsync(HttpMethod.Put, $"/api/drivers/{second.Id}/user", new { userId = _data.OrgUserA.Id, rowVersion = second.RowVersion });
        await DriverCalls.AssertFieldErrorAsync(taken, "userId");
        using var unknown = await _admin.SendAsync(HttpMethod.Put, $"/api/drivers/{second.Id}/user", new { userId = Guid.CreateVersion7(), rowVersion = second.RowVersion });
        await DriverCalls.AssertFieldErrorAsync(unknown, "userId");

        Assert.Null((await _admin.LinkAsync(first, null)).User);
        Assert.Equal(_data.OrgUserA.Id, (await _admin.LinkAsync(second, _data.OrgUserA.Id)).User!.Id);
    }

    [Fact]
    public async Task TheDateRulesAndTheSingleOpenAssignmentHold()
    {
        var vehicle = await AddVehicleAsync("DAT1");
        var driver = await _admin.AddAsync("Dates");

        using var future = await _admin.PostAsync("/api/vehicle-assignments", new { vehicleId = vehicle, driverId = driver.Id, startDate = _today.AddDays(1) });
        await DriverCalls.AssertFieldErrorAsync(future, "startDate");
        using var empty = await _admin.PostAsync("/api/vehicle-assignments", new { vehicleId = vehicle });
        await DriverCalls.AssertFieldErrorAsync(empty, "driverId");

        var assignment = await _admin.AssignAsync(vehicle, driver.Id, _today.AddDays(-10));
        using var again = await _admin.PostAsync("/api/vehicle-assignments", new { vehicleId = vehicle, driverId = driver.Id });
        await DriverCalls.AssertProblemTypeAsync(again, HttpStatusCode.Conflict, _alreadyAssigned);

        foreach (var wrong in new[] { _today.AddDays(-11), _today.AddDays(1) })
        {
            using var refused = await _admin.PostAsync($"/api/vehicle-assignments/{assignment.Id}/end", new { endDate = wrong });
            await DriverCalls.AssertFieldErrorAsync(refused, "endDate");
        }

        Assert.Equal(_today.AddDays(-10), (await _admin.EndAsync(assignment.Id, _today.AddDays(-10))).EndDate);
        using var twice = await _admin.PostAsync($"/api/vehicle-assignments/{assignment.Id}/end", new { });
        await DriverCalls.AssertProblemTypeAsync(twice, HttpStatusCode.Conflict, _rowChanged);

        // Ended, so the same driver can have the vehicle again; a second driver at the same time too. Current ones first.
        var current = await _admin.AssignAsync(vehicle, driver.Id, _today.AddDays(-20));
        var other = await _admin.AssignAsync(vehicle, (await _admin.AddAsync("Another")).Id);
        Assert.Equal([other.Id, current.Id, assignment.Id], (await HistoryAsync(vehicle)).Select(a => a.Id));
        Assert.Equal(["Another", "Dates"], (await VehicleAsync(_admin, vehicle)).AssignedDrivers.Select(d => d.Name));
    }

    [Fact]
    public async Task TwoRequestsAtTheSameMomentGiveOneLinkAndOneOpenAssignment()
    {
        var vehicle = await AddVehicleAsync("TWO1");
        var first = await _admin.AddAsync("First");
        var second = await _admin.AddAsync("Second");

        // Both wait for the vehicle's row, which the test holds, and go on one after the other.
        var assign = new { vehicleId = vehicle, driverId = first.Id };
        var assigned = await WhileLockedAsync("vehicle", vehicle,
            () => _admin.StatusAsync(HttpMethod.Post, "/api/vehicle-assignments", assign),
            () => _admin.StatusAsync(HttpMethod.Post, "/api/vehicle-assignments", assign));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], assigned.Order());

        // Two drivers, one user. Saving a link checks the user's row, which the test holds: the first request waits for it
        // with its link written but not committed, so the second passes its own check and only the index stops it.
        Task<HttpStatusCode> Link(DriverDetailResponse d) => _admin.StatusAsync(
            HttpMethod.Put, $"/api/drivers/{d.Id}/user", new { userId = _data.OrgUserA.Id, rowVersion = d.RowVersion });
        var linked = await WhileLockedAsync("app_user", _data.OrgUserA.Id, "driver", () => Link(first), () => Link(second));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], linked);
    }

    [Theory]
    [InlineData("vehicle")]
    [InlineData("driver")]
    public async Task ArchivingEndsTheOpenAssignmentsTodayAndNeitherCanThenBeAssigned(string archived)
    {
        var vehicle = await AddVehicleAsync("ARC1");
        var driver = await _admin.AddAsync("Archie");
        var old = await _admin.AssignAsync(vehicle, driver.Id, _today.AddDays(-9));
        await _admin.EndAsync(old.Id, _today.AddDays(-5));
        var open = await _admin.AssignAsync(vehicle, driver.Id, _today.AddDays(-3));

        Assert.Equal(HttpStatusCode.OK, await ArchiveAsync(archived, vehicle, driver));

        var history = await HistoryAsync(vehicle);
        Assert.Equal([(open.Id, _today), (old.Id, _today.AddDays(-5))], history.Select(a => (a.Id, a.EndDate!.Value)));
        using var refused = await _admin.PostAsync("/api/vehicle-assignments", new { vehicleId = vehicle, driverId = driver.Id });
        await DriverCalls.AssertFieldErrorAsync(refused, $"{archived}Id");

        if (archived == "driver")
        {
            // Restoring makes them active, not assigned.
            var now = await _admin.DriverAsync(driver.Id);
            var restored = await _admin.ReadAsync<DriverDetailResponse>($"/api/drivers/{driver.Id}/restore", HttpMethod.Post, new { rowVersion = now.RowVersion });
            Assert.Equal(("active", 0), (restored.Status, restored.CurrentVehicleCount));
        }
    }

    [Theory]
    [InlineData("vehicle", true)]
    [InlineData("vehicle", false)]
    [InlineData("driver", true)]
    [InlineData("driver", false)]
    public async Task ArchivingAndAssigningAtTheSameMomentLeaveNoOpenAssignment(string archived, bool archiveFirst)
    {
        var vehicle = await AddVehicleAsync("RACE1");
        var driver = await _admin.AddAsync("Racer");
        Func<Task<HttpStatusCode>> archive = () => ArchiveAsync(archived, vehicle, driver);
        Func<Task<HttpStatusCode>> assign = () => _admin.StatusAsync(HttpMethod.Post, "/api/vehicle-assignments", new { vehicleId = vehicle, driverId = driver.Id });

        // Both wait for the row that is archived; PostgreSQL serves them in the order they came.
        var results = await WhileLockedAsync(archived, archived == "vehicle" ? vehicle : driver.Id, archiveFirst ? [archive, assign] : [assign, archive]);

        Assert.Equal(archiveFirst ? [HttpStatusCode.OK, HttpStatusCode.BadRequest] : [HttpStatusCode.Created, HttpStatusCode.OK], results);
        Assert.Equal(0, await DriverCalls.OpenAssignmentsAsync(_factory, _data.TenantA));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArchivingAVehicleAndItsDriverAtTheSameMomentArchivesOneAndGivesTheOther409(bool vehicleFirst)
    {
        var vehicle = await AddVehicleAsync("BOTH1");
        var driver = await _admin.AddAsync("Both");
        var assignment = await _admin.AssignAsync(vehicle, driver.Id);
        Func<Task<HttpStatusCode>> archiveVehicle = () => ArchiveAsync("vehicle", vehicle, driver);
        Func<Task<HttpStatusCode>> archiveDriver = () => ArchiveAsync("driver", vehicle, driver);

        // Both have read the assignment as open and wait to end it.
        var results = await WhileLockedAsync(
            "vehicle_assignment", assignment.Id, vehicleFirst ? [archiveVehicle, archiveDriver] : [archiveDriver, archiveVehicle]);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], results);
        Assert.Equal(_today, (await HistoryAsync(vehicle)).Single().EndDate);
        Assert.Equal(vehicleFirst ? "active" : "archived", (await _admin.DriverAsync(driver.Id)).Status);
        Assert.Equal(vehicleFirst ? "archived" : "in_service", (await VehicleAsync(_admin, vehicle)).OperationalStatus);
    }

    [Fact]
    public async Task AnOrganisationUserAddsRecordsAndReadingsOnlyOnTheirDriversCurrentVehicles()
    {
        var mine = await AddVehicleAsync("MINE1");
        var other = await AddVehicleAsync("OTHER1");
        var user = await AsAsync(_data.OrgUserA);
        Assert.Equal(HttpStatusCode.Forbidden, await AddRecordAsync(user, mine)); // Linked to no driver.

        var driver = await _admin.LinkAsync(await _admin.AddAsync("Oscar"), _data.OrgUserA.Id);
        var assignment = await _admin.AssignAsync(mine, driver.Id);

        // The same access token as before: the rule is read from the database on each request.
        Assert.Equal(HttpStatusCode.Created, await AddRecordAsync(user, mine));
        Assert.Equal(HttpStatusCode.Created, await AddReadingAsync(user, mine));
        Assert.Equal(HttpStatusCode.Forbidden, await AddRecordAsync(user, other));
        Assert.Equal(HttpStatusCode.Forbidden, await AddReadingAsync(user, other));
        Assert.Equal(HttpStatusCode.Forbidden, await user.StatusAsync(HttpMethod.Post, $"/api/vehicles/{mine}/status", new { operationalStatus = "off_road", rowVersion = 1 }));

        Assert.True((await VehicleAsync(user, mine)).AssignedToMe);
        Assert.False((await VehicleAsync(user, other)).AssignedToMe);
        Assert.False((await VehicleAsync(_admin, mine)).AssignedToMe); // Someone else's.
        var list = await user.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles");
        Assert.Equal([("MINE1", true, "Oscar"), ("OTHER1", false, "")], list.Items.Select(v => (v.Plate, v.AssignedToMe, string.Join(",", v.AssignedDrivers.Select(d => d.Name)))));
        var filtered = await user.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles?assignedToMe=true");
        Assert.Equal((1, "MINE1"), (filtered.Total, filtered.Items.Single().Plate));
        Assert.Equal(new SignedInDriver(driver.Id, "Oscar"), (await user.ReadAsync<SignedInUserResponse>("/api/auth/me")).Driver);
        Assert.Null((await _admin.ReadAsync<SignedInUserResponse>("/api/auth/me")).Driver);

        await _admin.EndAsync(assignment.Id);
        Assert.Equal(HttpStatusCode.Forbidden, await AddRecordAsync(user, mine));
        Assert.Equal(HttpStatusCode.Forbidden, await AddReadingAsync(user, mine));

        // Archived, the driver gives nothing and is not named, though the link stays.
        await _admin.AssignAsync(mine, driver.Id);
        Assert.Equal(HttpStatusCode.Created, await AddReadingAsync(user, mine));
        Assert.Equal(HttpStatusCode.OK, await ArchiveAsync("driver", mine, await _admin.DriverAsync(driver.Id)));
        Assert.Equal(HttpStatusCode.Forbidden, await AddReadingAsync(user, mine));
        Assert.Null((await user.ReadAsync<SignedInUserResponse>("/api/auth/me")).Driver);
        Assert.Equal(_data.OrgUserA.Id, (await _admin.DriverAsync(driver.Id)).User!.Id);
    }

    [Fact]
    public async Task AFleetManagerManagesDriversButNotLinksAndAnAuditorOnlyReads()
    {
        var manager = await AsAsync(await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Manager", SystemRoles.FleetManager));
        var auditor = await AsAsync(await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Auditor", SystemRoles.ComplianceAuditor));
        var vehicle = await AddVehicleAsync("ROLE1");

        var driver = await manager.AddAsync("By the manager");
        var assignment = await manager.AssignAsync(vehicle, driver.Id);
        Assert.Equal(HttpStatusCode.Forbidden, await manager.StatusAsync(HttpMethod.Put, $"/api/drivers/{driver.Id}/user", new { userId = _data.OrgUserA.Id, rowVersion = driver.RowVersion }));

        Assert.Equal([assignment], (await auditor.DriverAsync(driver.Id)).Assignments);
        Assert.Single((await auditor.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers")).Items);
        Assert.Equal(HttpStatusCode.OK, await auditor.StatusAsync(HttpMethod.Get, $"/api/vehicles/{vehicle}/assignments"));
        foreach (var (method, path, body) in Writes(driver, vehicle, assignment.Id))
        {
            Assert.Equal(HttpStatusCode.Forbidden, await auditor.StatusAsync(method, path, body));
        }

        Assert.Equal(driver.RowVersion, (await _admin.DriverAsync(driver.Id)).RowVersion);
        Assert.Null((await HistoryAsync(vehicle)).Single().EndDate);
    }

    [Fact]
    public async Task WithoutDriverReadAUserSeesOnlyTheCurrentDriversOnAVehicle()
    {
        var vehicle = await AddVehicleAsync("SEE1");
        var driver = await _admin.AddAsync("Seen");
        var assignment = await _admin.AssignAsync(vehicle, driver.Id);
        var user = await AsAsync(_data.OrgUserA);

        Assert.Equal([new AssignedDriverResponse(driver.Id, "Seen")], (await VehicleAsync(user, vehicle)).AssignedDrivers);
        foreach (var path in new[] { "/api/drivers", $"/api/drivers/{driver.Id}", $"/api/vehicles/{vehicle}/assignments" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await user.StatusAsync(HttpMethod.Get, path));
            using var anonymous = await UserCalls.GetAsync(_client, null, path);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }

        foreach (var (method, path, body) in Writes(driver, vehicle, assignment.Id))
        {
            Assert.Equal(HttpStatusCode.Forbidden, await user.StatusAsync(method, path, body));
        }
    }

    private static IEnumerable<(HttpMethod Method, string Path, object Body)> Writes(DriverDetailResponse driver, Guid vehicle, Guid assignment) =>
    [
        (HttpMethod.Post, "/api/drivers", new { name = "New" }),
        (HttpMethod.Put, $"/api/drivers/{driver.Id}", new { name = "Changed", rowVersion = driver.RowVersion }),
        (HttpMethod.Post, $"/api/drivers/{driver.Id}/archive", new { rowVersion = driver.RowVersion }),
        (HttpMethod.Post, $"/api/drivers/{driver.Id}/restore", new { rowVersion = driver.RowVersion }),
        (HttpMethod.Put, $"/api/drivers/{driver.Id}/user", new { userId = (Guid?)null, rowVersion = driver.RowVersion }),
        (HttpMethod.Post, "/api/vehicle-assignments", new { vehicleId = vehicle, driverId = driver.Id }),
        (HttpMethod.Post, $"/api/vehicle-assignments/{assignment}/end", new { }),
    ];

    private async Task<DriverCalls> AsAsync(TestAccount account) => new(_client, await AuthTestData.SignInAsync(_client, account));

    private Task<Guid> AddVehicleAsync(string plate) => VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, plate);

    private Task<List<VehicleAssignmentResponse>> HistoryAsync(Guid vehicle) => _admin.ReadAsync<List<VehicleAssignmentResponse>>($"/api/vehicles/{vehicle}/assignments");

    private static Task<VehicleResponse> VehicleAsync(DriverCalls caller, Guid vehicle) => caller.ReadAsync<VehicleResponse>($"/api/vehicles/{vehicle}");

    private async Task<string[]> NamesAsync(string query) =>
        [.. (await _admin.ReadAsync<PagedResponse<DriverResponse>>($"/api/drivers{query}")).Items.Select(d => d.Name)];

    private static Task<HttpStatusCode> AddRecordAsync(DriverCalls caller, Guid vehicle) =>
        caller.StatusAsync(HttpMethod.Post, $"/api/vehicles/{vehicle}/records", new { obligationCode = "wof", issuedOn = "2026-06-01", expiryDate = "2026-12-01" });

    private static Task<HttpStatusCode> AddReadingAsync(DriverCalls caller, Guid vehicle) =>
        caller.StatusAsync(HttpMethod.Post, $"/api/vehicles/{vehicle}/odometer-readings", new { readingKm = 1_000 });

    private async Task<HttpStatusCode> ArchiveAsync(string what, Guid vehicle, DriverDetailResponse driver) =>
        what == "driver"
            ? await _admin.StatusAsync(HttpMethod.Post, $"/api/drivers/{driver.Id}/archive", new { rowVersion = driver.RowVersion })
            : await _admin.StatusAsync(
                HttpMethod.Post,
                $"/api/vehicles/{vehicle}/status",
                new { operationalStatus = "archived", rowVersion = (await VehicleTestData.LoadAsync(_factory, _data.TenantA, vehicle)).RowVersion });

    // Holds the row while the requests start in order, each waiting for it, then lets it go.
    private Task<HttpStatusCode[]> WhileLockedAsync(string table, Guid id, params Func<Task<HttpStatusCode>>[] requests) =>
        WhileLockedAsync(table, id, table, requests);

    // `waiting` is the table the waiting statements name, when it is not the locked one.
    private async Task<HttpStatusCode[]> WhileLockedAsync(string table, Guid id, string waiting, params Func<Task<HttpStatusCode>>[] requests)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand($"SELECT 1 FROM {table} WHERE id = @id FOR UPDATE", connection, transaction))
        {
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteScalarAsync();
        }

        var running = new List<Task<HttpStatusCode>>();
        foreach (var request in requests)
        {
            running.Add(Task.Run(request));
            await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, waiting, running.Count);
        }

        await transaction.CommitAsync();
        return await Task.WhenAll(running);
    }
}
