using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using FleetCheck.Integration.Tests.Todos;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Drivers;

/// <summary>
/// specs/vehicles.md, "Driver licences and their reminder" (FR-V4), criteria 1 to 7; criterion 8 is in
/// <c>TenantIsolation/DriverTenantTests</c>. "Today" starts at 14 December 2026. Dana is a Driver user linked to a driver
/// who has the vehicle LIC1.
/// </summary>
public sealed class DriverLicenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _mine = "/api/auth/me/licence";

    private static readonly string[] _mayAssign = ["vehicle:read", "vehicle:assign"];
    private static readonly string[] _mayReadDrivers = ["vehicle:read", "driver:read", "todo:read", "todo:write"];

    private readonly FixedBusinessDate _today = new(new DateOnly(2026, 12, 14));

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private DriverCalls _dana = null!; // As above.
    private Guid _driver;
    private Guid _vehicle;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<IBusinessDate>(_today));
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = await AsAsync(_data.OrgAdminA);
        var account = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Dana", SystemRoles.Driver);
        _dana = await AsAsync(account);
        _driver = (await _admin.LinkAsync(await _admin.AddAsync("Dana"), account.Id)).Id;
        _vehicle = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LIC1");
        await _admin.AssignAsync(_vehicle, _driver);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task TheDriverAndTheOrgAdminEachSeeTheDateTheOtherEntered()
    {
        var none = await _dana.ReadAsync<MyLicenceResponse>(_mine);
        Assert.Equal((null, "none"), (none.ExpiresOn, none.Status));

        var saved = await SetMineAsync(new DateOnly(2027, 2, 5));
        Assert.Equal((new DateOnly(2027, 2, 5), "due_soon"), (saved.ExpiresOn, saved.Status));
        Assert.Equal(new DriverLicenceResponse(new DateOnly(2027, 2, 5), "due_soon"), (await _admin.DriverAsync(_driver)).Licence);

        var changed = await SetAsync(_driver, new DateOnly(2030, 1, 1));
        Assert.Equal(new DriverLicenceResponse(new DateOnly(2030, 1, 1), "ok"), changed.Licence);
        Assert.Equal(new DateOnly(2030, 1, 1), (await _dana.ReadAsync<MyLicenceResponse>(_mine)).ExpiresOn);

        Assert.Equal("none", (await SetMineAsync(null)).Status);
        var audited = await AuditRows.OfEntityAsync(postgres.ConnectionString, _driver);
        Assert.Equal(3, audited.SelectMany(r => r.Fields).Count(f => f.Field == "licence_expires_on" && (f.OldValue, f.NewValue) != (null, null)));
    }

    [Fact]
    public async Task TheDailyJobMovesTheToDoAsDaysPass()
    {
        await SetMineAsync(new DateOnly(2027, 6, 15)); // One day more than 6 months.
        Assert.Empty(await LicenceTodosAsync(_dana));

        await OnDayAsync(new DateOnly(2026, 12, 15));
        var todo = (await LicenceTodosAsync(_dana)).Single();
        Assert.Equal(("driver_licence", "low", "Driver licence of Dana expires on 15 June 2027"), (todo.Source, todo.Priority, todo.Title));
        Assert.Equal((null, new TodoDriverResponse(_driver, "Dana", true)), (todo.Vehicle, todo.Driver));
        Assert.Equal(new TodoDriverResponse(_driver, "Dana", false), (await LicenceTodosAsync(_admin)).Single().Driver);

        await SetMineAsync(new DateOnly(2027, 6, 15)); // The same date again.
        Assert.Equal(todo.Id, (await LicenceTodosAsync(_dana)).Single().Id);

        Assert.Equal(HttpStatusCode.OK, await CloseAsync(_dana, (await LicenceTodosAsync(_dana)).Single(), "dismiss"));
        await OnDayAsync(new DateOnly(2027, 4, 15));
        Assert.Empty(await LicenceTodosAsync(_dana));

        await OnDayAsync(new DateOnly(2027, 4, 16)); // 60 days before.
        Assert.Equal("normal", (await LicenceTodosAsync(_dana)).Single().Priority);
        await OnDayAsync(new DateOnly(2027, 6, 16));
        Assert.Equal(("high", "Driver licence of Dana expired on 15 June 2027"), (await LicenceTodosAsync(_dana)).Select(t => (t.Priority, t.Title)).Single());

        await SetMineAsync(new DateOnly(2029, 6, 15));
        Assert.Empty(await LicenceTodosAsync(_admin));
    }

    [Fact]
    public async Task RenamingArchivingAndRestoringTheDriverChangeTheToDo()
    {
        await SetAsync(_driver, new DateOnly(2027, 1, 1));

        var renamed = await WriteAsync(HttpMethod.Put, "", v => new { name = "Dana Reid", rowVersion = v });
        Assert.Equal("Driver licence of Dana Reid expires on 1 January 2027", (await LicenceTodosAsync(_admin)).Single().Title);

        await WriteAsync(HttpMethod.Post, "/archive", v => new { rowVersion = v });
        Assert.Empty(await LicenceTodosAsync(_admin));
        Assert.Equal(renamed.Licence, (await _admin.DriverAsync(_driver)).Licence);

        await WriteAsync(HttpMethod.Post, "/restore", v => new { rowVersion = v });
        Assert.Single(await LicenceTodosAsync(_admin));
    }

    [Fact]
    public async Task AnExpiredLicenceStopsANewAssignmentAndLeavesTheCurrentOne()
    {
        var other = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LIC2");
        await SetAsync(_driver, new DateOnly(2026, 12, 13));

        using (var refused = await AssignAsync(_admin, other))
        {
            Assert.Equal(
                "This driver's licence expired on 13 December 2026. Update the date once it is renewed.", await MessageAsync(refused));
        }

        // The vehicle they have stays theirs, and says it to who may see it.
        Assert.Equal([new AssignedDriverResponse(_driver, "Dana", true)], (await VehicleAsync(_admin)).AssignedDrivers);
        Assert.Equal([new AssignedDriverResponse(_driver, "Dana", true)], (await VehicleAsync(_dana)).AssignedDrivers);
        Assert.Equal([new AssignedDriverResponse(_driver, "Dana", false)], (await VehicleAsync(await AsAsync(_data.OrgUserA))).AssignedDrivers);
        Assert.True((await _admin.ReadAsync<List<VehicleAssignmentResponse>>($"/api/vehicles/{_vehicle}/assignments")).Single().Driver.LicenceExpired);

        // The day itself is still valid, and so is a driver who gave no date.
        foreach (var date in new DateOnly?[] { _today.Date, null, new DateOnly(2036, 12, 13) })
        {
            await SetAsync(_driver, date);
            var assigned = await _admin.AssignAsync(other, _driver);
            await _admin.EndAsync(assigned.Id);
        }
    }

    [Fact]
    public async Task WhoMayAssignButNotSeeLicencesIsRefusedWithoutTheDate()
    {
        var other = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LIC2");
        await SetAsync(_driver, new DateOnly(2026, 12, 13));
        var role = await _admin.ReadAsync<RoleResponse>(
            "/api/roles", HttpMethod.Post, new { name = "Dispatcher", vehicleScope = "all", permissions = _mayAssign });
        var user = await _admin.ReadAsync<UserResponse>($"/api/users/{_data.OrgUserA.Id}");
        await _admin.ReadAsync<UserResponse>(
            $"/api/users/{user.Id}", HttpMethod.Put, new { displayName = user.DisplayName, roles = new[] { role.Id }, rowVersion = user.RowVersion });

        using var refused = await AssignAsync(await AsAsync(_data.OrgUserA), other);

        Assert.Equal("This driver's licence has expired.", await MessageAsync(refused));
    }

    [Fact]
    public async Task ADateChangedAtTheSameMomentAsAnAssignmentCounts()
    {
        var other = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LIC2");
        var version = (await _admin.DriverAsync(_driver)).RowVersion;

        // Both wait for the driver's row, the date first.
        var answers = await DriverCalls.WhileLockedAsync(
            postgres.ConnectionString, "driver", _driver, "driver",
            () => _admin.StatusAsync(HttpMethod.Put, $"/api/drivers/{_driver}/licence", new { expiresOn = "2026-12-13", rowVersion = version }),
            () => _admin.StatusAsync(HttpMethod.Post, "/api/vehicle-assignments", new { vehicleId = other, driverId = _driver }));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], answers);
        Assert.Equal(1, await DriverCalls.OpenAssignmentsAsync(_factory, _data.TenantA)); // LIC1's.
    }

    [Fact]
    public async Task ADriverSeesAndClosesOnlyTheirOwn()
    {
        var colleague = await _admin.AddAsync("Colleague");
        await _admin.AssignAsync(_vehicle, colleague.Id); // On the same vehicle, so Dana sees the name.
        await SetAsync(colleague.Id, new DateOnly(2026, 12, 1));
        await SetAsync(_driver, new DateOnly(2027, 1, 1));
        var theirs = (await LicenceTodosAsync(_admin)).Single(t => t.Driver!.Id == colleague.Id);

        Assert.Equal(_driver, (await LicenceTodosAsync(_dana)).Single().Driver!.Id);
        Assert.Equal(HttpStatusCode.NotFound, await CloseAsync(_dana, theirs, "done"));
        Assert.Equal(HttpStatusCode.NotFound, await CloseAsync(_dana, theirs, "dismiss"));
        Assert.DoesNotContain((await VehicleAsync(_dana)).AssignedDrivers, d => d.LicenceExpired);
        Assert.Equal(HttpStatusCode.Forbidden, await _dana.StatusAsync(HttpMethod.Put, $"/api/drivers/{_driver}/licence", new { expiresOn = "2030-01-01", rowVersion = 1 }));
        Assert.Null((await _dana.ReadAsync<DashboardResponse>("/api/dashboard")).DriverLicences);

        // An Organisation User sees all vehicles but no drivers; an auditor sees the licences and changes nothing.
        var user = await AsAsync(_data.OrgUserA);
        Assert.Empty(await LicenceTodosAsync(user));
        Assert.Null((await user.ReadAsync<DashboardResponse>("/api/dashboard")).DriverLicences);
        var auditor = await AsAsync(await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Auditor", SystemRoles.ComplianceAuditor));
        Assert.Equal(2, (await LicenceTodosAsync(auditor)).Count);
        Assert.Equal("overdue", (await auditor.DriverAsync(colleague.Id)).Licence!.Status);
        Assert.Equal(new DriverLicenceCountsResponse(1, 1), (await auditor.ReadAsync<DashboardResponse>("/api/dashboard")).DriverLicences);
        Assert.Equal(HttpStatusCode.Forbidden, await auditor.StatusAsync(HttpMethod.Put, $"/api/drivers/{colleague.Id}/licence", new { expiresOn = "2030-01-01", rowVersion = 1 }));

        Assert.Equal(HttpStatusCode.OK, await CloseAsync(_admin, theirs, "done"));
    }

    [Fact]
    public async Task WhoSeesAllLicencesButMayNotEditDriversClosesNoToDo()
    {
        var role = await _admin.ReadAsync<RoleResponse>(
            "/api/roles", HttpMethod.Post, new { name = "Reader", vehicleScope = "all", permissions = _mayReadDrivers });
        var user = await _admin.ReadAsync<UserResponse>($"/api/users/{_data.OrgUserA.Id}");
        await _admin.ReadAsync<UserResponse>(
            $"/api/users/{user.Id}", HttpMethod.Put, new { displayName = user.DisplayName, roles = new[] { role.Id }, rowVersion = user.RowVersion });
        await SetAsync(_driver, new DateOnly(2027, 1, 1));
        var reader = await AsAsync(_data.OrgUserA);
        var todo = (await LicenceTodosAsync(reader)).Single();

        Assert.Equal(HttpStatusCode.Forbidden, await CloseAsync(reader, todo, "done"));
        Assert.Equal(HttpStatusCode.Forbidden, await CloseAsync(reader, todo, "dismiss"));

        Assert.Equal(todo.Id, (await LicenceTodosAsync(_admin)).Single().Id);
    }

    [Fact]
    public async Task TheStatusFollowsTheOrganisationsOwnDate()
    {
        // Already the 15th in Auckland, the day after the expiry; still the 14th in Sydney, the expiry day itself.
        var other = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, "LIC2");
        (_today.Date, _today.InSydney) = (new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 14));
        await TestDatabases.ExecuteAsync(
            postgres.ConnectionString, "UPDATE tenant SET time_zone = 'Australia/Sydney' WHERE id = @id", new NpgsqlParameter("id", _data.TenantA));

        Assert.Equal("due_soon", (await SetMineAsync(new DateOnly(2026, 12, 14))).Status);
        Assert.Equal("due_soon", (await _dana.ReadAsync<MyLicenceResponse>(_mine)).Status);
        Assert.Equal("due_soon", (await _admin.DriverAsync(_driver)).Licence!.Status);
        Assert.Equal(["Dana"], await NamesAsync("licenceStatus=due_soon"));
        Assert.Equal(new DriverLicenceCountsResponse(0, 1), (await _admin.ReadAsync<DashboardResponse>("/api/dashboard")).DriverLicences);
        Assert.False((await VehicleAsync(_admin)).AssignedDrivers.Single().LicenceExpired);
        await OnDayAsync(_today.Date);
        Assert.Equal("normal", (await LicenceTodosAsync(_admin)).Single().Priority);
        await _admin.AssignAsync(other, _driver);
    }

    [Fact]
    public async Task WhoSeesDriversButOnlyTheirOwnVehiclesSeesNoOtherLicence()
    {
        var role = await _admin.ReadAsync<RoleResponse>(
            "/api/roles", HttpMethod.Post, new { name = "Reader", vehicleScope = "assigned", permissions = _mayReadDrivers });
        var reader = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Reader", SystemRoles.Driver);
        var user = await _admin.ReadAsync<UserResponse>($"/api/users/{reader.Id}");
        await _admin.ReadAsync<UserResponse>($"/api/users/{user.Id}", HttpMethod.Put, new { displayName = user.DisplayName, roles = new[] { role.Id }, rowVersion = user.RowVersion });
        await SetAsync(_driver, new DateOnly(2026, 12, 1));
        await SetAsync((await _admin.AddAsync("Aaron")).Id, new DateOnly(2030, 1, 1));
        await SetAsync((await _admin.AddAsync("Zoe")).Id, new DateOnly(2035, 1, 1));
        var calls = await AsAsync(reader);

        Assert.All((await calls.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers")).Items, d => Assert.Null(d.Licence));
        Assert.Null((await calls.DriverAsync(_driver)).Licence);
        Assert.Equal(0, (await calls.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers?licenceStatus=overdue")).Total);
        foreach (var sort in new[] { "licenceExpiresOn", "-licenceExpiresOn" })
        {
            // By name both ways: the order says nothing.
            Assert.Equal(["Aaron", "Dana", "Zoe"], (await calls.ReadAsync<PagedResponse<DriverResponse>>($"/api/drivers?sort={sort}")).Items.Select(d => d.Name));
        }

        Assert.Empty(await LicenceTodosAsync(calls));
    }

    [Fact]
    public async Task TheListFiltersAndSortsByTheLicence()
    {
        await SetAsync(_driver, _today.Date.AddDays(-1));
        foreach (var (name, date) in new (string, DateOnly?)[]
        {
            ("Today", _today.Date), ("Sixty", _today.Date.AddDays(60)), ("Sixty-one", _today.Date.AddDays(61)),
            ("Half", _today.Date.AddMonths(6)), ("Later", _today.Date.AddMonths(6).AddDays(1)), ("Nothing", null),
        })
        {
            await SetAsync((await _admin.AddAsync(name)).Id, date);
        }

        Assert.Equal(["Dana"], await NamesAsync("licenceStatus=overdue"));
        Assert.Equal(["Sixty", "Today"], await NamesAsync("licenceStatus=due_soon"));
        Assert.Equal(["Half", "Sixty-one"], await NamesAsync("licenceStatus=renewable"));
        Assert.Equal(["Later"], await NamesAsync("licenceStatus=ok"));
        Assert.Equal(["Nothing"], await NamesAsync("licenceStatus=none"));
        Assert.Equal(["Dana", "Today", "Sixty", "Sixty-one", "Half", "Later", "Nothing"], await NamesAsync("sort=licenceExpiresOn"));
        Assert.Equal(["Later", "Half", "Sixty-one", "Sixty", "Today", "Dana", "Nothing"], await NamesAsync("sort=-licenceExpiresOn"));
        Assert.Equal(new DriverLicenceCountsResponse(1, 2), (await _admin.ReadAsync<DashboardResponse>("/api/dashboard")).DriverLicences);

        using var wrong = await _admin.SendAsync(HttpMethod.Get, "/api/drivers?licenceStatus=expired");
        await DriverCalls.AssertFieldErrorAsync(wrong, "licenceStatus");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnlinkedOrArchivedTheUserGets404FromTheNextRequest(bool unlink)
    {
        var read = await SetMineAsync(new DateOnly(2026, 12, 20));
        var driver = await _admin.DriverAsync(_driver);
        if (unlink)
        {
            await _admin.LinkAsync(driver, null);
        }
        else
        {
            await WriteAsync(HttpMethod.Post, "/archive", v => new { rowVersion = v });
        }

        Assert.Equal(HttpStatusCode.NotFound, await _dana.StatusAsync(HttpMethod.Get, _mine));
        Assert.Equal(HttpStatusCode.NotFound, await _dana.StatusAsync(HttpMethod.Put, _mine, new { expiresOn = "2030-01-01", rowVersion = read.RowVersion }));
        Assert.Empty(await LicenceTodosAsync(_dana));
        Assert.Equal(new DateOnly(2026, 12, 20), (await _admin.DriverAsync(_driver)).Licence!.ExpiresOn);
    }

    [Fact]
    public async Task AStaleOrMissingVersionIsRefusedAndWithoutADriverThereIsNoLicence()
    {
        var read = await _dana.ReadAsync<MyLicenceResponse>(_mine);
        await SetAsync(_driver, new DateOnly(2030, 1, 1));

        foreach (var (calls, path) in new[] { (_dana, _mine), (_admin, $"/api/drivers/{_driver}/licence") })
        {
            using var stale = await calls.SendAsync(HttpMethod.Put, path, new { expiresOn = "2031-01-01", rowVersion = read.RowVersion });
            await DriverCalls.AssertProblemTypeAsync(stale, HttpStatusCode.Conflict, "urn:fleetcheck:problem:row-changed");
            using var none = await calls.SendAsync(HttpMethod.Put, path, new { expiresOn = "2031-01-01" });
            await DriverCalls.AssertFieldErrorAsync(none, "rowVersion");
        }

        foreach (var account in new[] { _data.OrgAdminA, _data.SuperAdmin })
        {
            var calls = await AsAsync(account);
            Assert.Equal(HttpStatusCode.NotFound, await calls.StatusAsync(HttpMethod.Get, _mine));
            Assert.Equal(HttpStatusCode.NotFound, await calls.StatusAsync(HttpMethod.Put, _mine, new { expiresOn = "2031-01-01", rowVersion = 1 }));
        }

        using var anonymous = await UserCalls.GetAsync(_client, null, _mine);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(new DateOnly(2030, 1, 1), (await _admin.DriverAsync(_driver)).Licence!.ExpiresOn);
    }

    private async Task<DriverCalls> AsAsync(TestAccount account) => new(_client, await AuthTestData.SignInAsync(_client, account));

    private async Task<MyLicenceResponse> SetMineAsync(DateOnly? expiresOn) =>
        await _dana.ReadAsync<MyLicenceResponse>(
            _mine, HttpMethod.Put, new { expiresOn, rowVersion = (await _dana.ReadAsync<MyLicenceResponse>(_mine)).RowVersion });

    private async Task<DriverDetailResponse> SetAsync(Guid driver, DateOnly? expiresOn) =>
        await _admin.ReadAsync<DriverDetailResponse>(
            $"/api/drivers/{driver}/licence", HttpMethod.Put, new { expiresOn, rowVersion = (await _admin.DriverAsync(driver)).RowVersion });

    private async Task<DriverDetailResponse> WriteAsync(HttpMethod method, string suffix, Func<uint, object> body) =>
        await _admin.ReadAsync<DriverDetailResponse>($"/api/drivers/{_driver}{suffix}", method, body((await _admin.DriverAsync(_driver)).RowVersion));

    private Task<VehicleResponse> VehicleAsync(DriverCalls caller) => caller.ReadAsync<VehicleResponse>($"/api/vehicles/{_vehicle}");

    private Task<HttpResponseMessage> AssignAsync(DriverCalls caller, Guid vehicle) =>
        caller.PostAsync("/api/vehicle-assignments", new { vehicleId = vehicle, driverId = _driver });

    private static async Task<string?> MessageAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await UserCalls.ReadJsonAsync(response)).GetProperty("errors").GetProperty("driverId")[0].GetString();
    }

    private async Task<List<string>> NamesAsync(string query) =>
        [.. (await _admin.ReadAsync<PagedResponse<DriverResponse>>($"/api/drivers?{query}")).Items.Select(d => d.Name)];

    private static async Task<List<TodoResponse>> LicenceTodosAsync(DriverCalls caller) =>
        [.. (await caller.ReadAsync<PagedResponse<TodoResponse>>("/api/todos?status=open&pageSize=100")).Items.Where(t => t.Source == "driver_licence")];

    private static Task<HttpStatusCode> CloseAsync(DriverCalls caller, TodoResponse todo, string action) =>
        caller.StatusAsync(HttpMethod.Post, $"/api/todos/{todo.Id}/{action}", new { rowVersion = todo.RowVersion });

    private async Task OnDayAsync(DateOnly day)
    {
        _today.Date = day;
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RunDailyAsync(CancellationToken.None);
    }
}
