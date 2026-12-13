using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Users;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Vehicles;

namespace FleetCheck.Integration.Tests.Roles;

/// <summary>
/// specs/roles-and-permissions.md, 3.6, criteria 2 to 4: what a user limited to their driver's vehicles sees. Criterion 1
/// is in <c>DriverRoleMigrationTests</c>, 5 in <c>RoleTests</c>, 6 in <c>TodoTests</c> and <c>DashboardTests</c>, 7 in
/// <c>VehicleScopeTenantTests</c>. Each test has an organisation with two vehicles, MINE1 and OTHER1, each with an
/// overdue WoF and so one to-do, and a Driver user linked to the driver of MINE1. Every request uses the access token
/// from before the change under test.
/// </summary>
public sealed class VehicleScopeTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private DriverCalls _admin = null!; // As above: the Org Admin of A.
    private TestAccount _account = null!; // As above: the Driver user.
    private DriverCalls _user = null!; // As above: their calls.
    private DriverDetailResponse _driver = null!; // As above.
    private VehicleAssignmentResponse _assignment = null!; // As above.
    private Guid _mine;
    private Guid _other;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        _admin = await AsAsync(_data.OrgAdminA);
        _account = await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Dana", SystemRoles.Driver);
        _user = await AsAsync(_account);
        _mine = await AddVehicleAsync("MINE1");
        _other = await AddVehicleAsync("OTHER1");
        _driver = await _admin.LinkAsync(await _admin.AddAsync("Dana"), _account.Id);
        _assignment = await _admin.AssignAsync(_mine, _driver.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task ADriverUserSeesOnlyTheVehiclesOfTheirDriverEverywhere()
    {
        await AssertSeesAsync(_user, "MINE1");
        Assert.Equal((0, 0), (await CountAsync("?search=OTHER"), await CountAsync("?complianceStatus=ok")));
        Assert.Equal((1, 1), (await CountAsync("?search=mine"), await CountAsync("?notRoadLegal=true")));
        Assert.Equal("MINE1", (await _user.ReadAsync<VehicleResponse>($"/api/vehicles/{_mine}")).Plate);

        var todo = (await TodosAsync(_user)).Single();
        Assert.Equal(("MINE1", true), (todo.Vehicle!.Plate, todo.Vehicle.AssignedToMe));
        Assert.Equal(HttpStatusCode.OK, await CloseAsync(_user, todo, "done"));
        Assert.Empty(await TodosAsync(_user));
        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.Created), (await AddRecordAsync(_user, _mine), await AddReadingAsync(_user, _mine, 1_000)));
    }

    [Fact]
    public async Task AnotherVehicleAndItsTodoAre404AsIfTheyDidNotExistAndStayUnchanged()
    {
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, _other);
        var todo = (await TodosAsync(_admin)).Single(t => t.Vehicle!.Id == _other);

        Assert.Equal(HttpStatusCode.NotFound, await _user.StatusAsync(HttpMethod.Get, $"/api/vehicles/{_other}"));
        Assert.Equal(HttpStatusCode.NotFound, await AddRecordAsync(_user, _other));
        Assert.Equal(HttpStatusCode.NotFound, await AddReadingAsync(_user, _other, 1_000));
        Assert.Equal(HttpStatusCode.NotFound, await CloseAsync(_user, todo, "done"));
        Assert.Equal(HttpStatusCode.NotFound, await CloseAsync(_user, todo, "dismiss"));

        var after = await VehicleTestData.LoadAsync(_factory, _data.TenantA, _other);
        Assert.Equal((before.RowVersion, before.Records, before.Readings), (after.RowVersion, after.Records, after.Readings));
        Assert.Equal(todo.RowVersion, (await TodosAsync(_admin)).Single(t => t.Id == todo.Id).RowVersion);
    }

    [Theory]
    [InlineData("unlinked")]
    [InlineData("archived")]
    [InlineData("ended")]
    public async Task WithoutACurrentVehicleADriverUserSeesEmptyListsFromTheNextRequest(string what)
    {
        await AssertSeesAsync(_user, "MINE1");

        var driver = await _admin.DriverAsync(_driver.Id);
        switch (what)
        {
            case "unlinked":
                await _admin.LinkAsync(driver, null);
                break;
            case "archived":
                Assert.Equal(HttpStatusCode.OK, await _admin.StatusAsync(HttpMethod.Post, $"/api/drivers/{driver.Id}/archive", new { rowVersion = driver.RowVersion }));
                break;
            default:
                await _admin.EndAsync(_assignment.Id);
                break;
        }

        await AssertSeesAsync(_user);
        Assert.Equal(HttpStatusCode.NotFound, await _user.StatusAsync(HttpMethod.Get, $"/api/vehicles/{_mine}"));
        Assert.Equal(HttpStatusCode.NotFound, await AddReadingAsync(_user, _mine, 1_000));
    }

    [Fact]
    public async Task ARoleThatReachesEveryVehicleLiftsTheLimitUntilItIsTakenAwayOrLimitedItself()
    {
        var wide = await CreateRoleAsync("Office", "all");
        var driverRole = await AuthTestData.RoleIdAsync(_factory, _data.TenantA, SystemRoles.Driver);

        await GiveAsync(driverRole, wide.Id);
        await AssertSeesAsync(_user, "MINE1", "OTHER1");

        // Two limited roles are a limit; and a scope changed on the role itself counts for everyone who holds it.
        var limited = await _admin.ReadAsync<RoleResponse>(
            $"/api/roles/{wide.Id}", HttpMethod.Put, new { name = wide.Name, vehicleScope = "assigned", permissions = wide.Permissions, rowVersion = wide.RowVersion });
        Assert.Equal("assigned", limited.VehicleScope);
        await AssertSeesAsync(_user, "MINE1");
        await _admin.ReadAsync<RoleResponse>(
            $"/api/roles/{wide.Id}", HttpMethod.Put, new { name = wide.Name, vehicleScope = "all", permissions = wide.Permissions, rowVersion = limited.RowVersion });
        await AssertSeesAsync(_user, "MINE1", "OTHER1");

        await GiveAsync(driverRole);
        await AssertSeesAsync(_user, "MINE1");
    }

    [Fact]
    public async Task ATokenFromBeforeTheRolesWereLimitedAddsNoVehicle()
    {
        var editor = await CreateRoleAsync("Editor", "all", "vehicle:read", "vehicle:write");
        await GiveAsync(editor.Id);
        var user = await AsAsync(_account);
        Assert.Equal(HttpStatusCode.Created, await AddAsync("NEW1"));

        await GiveAsync(await AuthTestData.RoleIdAsync(_factory, _data.TenantA, SystemRoles.Driver));

        Assert.Equal(HttpStatusCode.Forbidden, await AddAsync("NEW2"));
        Assert.Equal(0, (await _admin.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles?search=NEW2")).Total);

        Task<HttpStatusCode> AddAsync(string plate) => user.StatusAsync(HttpMethod.Post, "/api/vehicles", VehicleTestData.VehicleBody(plate));
    }

    [Fact]
    public async Task ADisabledRoleNoLongerLiftsTheLimit()
    {
        var wide = await CreateRoleAsync("Office", "all");
        await GiveAsync(await AuthTestData.RoleIdAsync(_factory, _data.TenantA, SystemRoles.Driver), wide.Id);

        // A role can be disabled only while no active user holds it, so the user is disabled meanwhile.
        await UserAsync("disable");
        Assert.Equal(HttpStatusCode.OK, await _admin.StatusAsync(HttpMethod.Post, $"/api/roles/{wide.Id}/disable", new { rowVersion = wide.RowVersion }));
        await UserAsync("enable");

        await AssertSeesAsync(await AsAsync(_account), "MINE1");
    }

    [Fact]
    public async Task ALimitedRoleThatSeesDriversSeesNoPlateOfAnotherVehicle()
    {
        await _admin.AssignAsync(_other, _driver.Id);
        await _admin.EndAsync((await _admin.DriverAsync(_driver.Id)).Assignments.Single(a => a.Vehicle.Id == _other).Id);
        var colleague = await _admin.AddAsync("Colin");
        await _admin.AssignAsync(_other, colleague.Id);
        var role = await CreateRoleAsync("Lead driver", "assigned", "vehicle:read", "driver:read");
        await GiveAsync(role.Id);
        var user = await AsAsync(_account);

        var drivers = await user.ReadAsync<PagedResponse<DriverResponse>>("/api/drivers");
        Assert.Equal([("Colin", 0), ("Dana", 1)], drivers.Items.Select(d => (d.Name, d.CurrentVehicleCount)));
        Assert.Equal((0, 0), ((await user.DriverAsync(colleague.Id)).CurrentVehicleCount, (await user.DriverAsync(colleague.Id)).Assignments.Count));
        Assert.Equal(["MINE1"], (await user.DriverAsync(_driver.Id)).Assignments.Select(a => a.Vehicle.Plate));
        Assert.Equal(HttpStatusCode.OK, await user.StatusAsync(HttpMethod.Get, $"/api/vehicles/{_mine}/assignments"));
        Assert.Equal(HttpStatusCode.NotFound, await user.StatusAsync(HttpMethod.Get, $"/api/vehicles/{_other}/assignments"));
    }

    [Theory]
    [InlineData("todo", HttpStatusCode.NotFound)]
    [InlineData("reading", HttpStatusCode.Forbidden)]
    [InlineData("record", HttpStatusCode.Forbidden)]
    public async Task AWriteThatWaitsWhileTheAssignmentEndsIsRefused(string write, HttpStatusCode refused)
    {
        Assert.Equal(HttpStatusCode.Created, await AddReadingAsync(_admin, _mine, 5_000));
        var todo = (await TodosAsync(_user)).Single();
        var before = await VehicleTestData.LoadAsync(_factory, _data.TenantA, _mine);

        // Both wait for the vehicle's row; the end was first. The reading is lower than the latest: it must not slip
        // through because the user no longer sees that one.
        var results = await DriverCalls.WhileLockedAsync(
            postgres.ConnectionString, "vehicle", _mine, "vehicle",
            () => _admin.StatusAsync(HttpMethod.Post, $"/api/vehicle-assignments/{_assignment.Id}/end", new { }),
            () => write switch
            {
                "todo" => CloseAsync(_user, todo, "done"),
                "record" => AddRecordAsync(_user, _mine),
                _ => AddReadingAsync(_user, _mine, 10),
            });

        Assert.Equal([HttpStatusCode.OK, refused], results);
        var after = await VehicleTestData.LoadAsync(_factory, _data.TenantA, _mine);
        Assert.Equal((before.Records, before.Readings), (after.Records, after.Readings));
        Assert.Contains(await TodosAsync(_admin), t => t.Id == todo.Id);
    }

    // The same vehicles in the list and its total, the to-dos and theirs, and the dashboard. Each has one overdue WoF.
    private static async Task AssertSeesAsync(DriverCalls user, params string[] plates)
    {
        var list = await user.ReadAsync<PagedResponse<VehicleSummaryResponse>>("/api/vehicles");
        Assert.Equal(plates, list.Items.Select(v => v.Plate));
        Assert.Equal(plates.Length, list.Total);

        var todos = await user.ReadAsync<PagedResponse<TodoResponse>>("/api/todos");
        Assert.Equal(plates, todos.Items.Select(t => t.Vehicle!.Plate).Order(StringComparer.Ordinal));
        Assert.Equal(plates.Length, todos.Total);

        var dashboard = await user.ReadAsync<DashboardResponse>("/api/dashboard");
        Assert.Equal(new ComplianceCountsResponse(0, 0, plates.Length, 0), dashboard.ComplianceCounts);
        Assert.Equal((plates.Length, plates.Length), (dashboard.NotRoadLegalCount, dashboard.DueByObligation.Sum(d => d.Overdue)));
        Assert.Equal(plates, dashboard.Next30Days.Select(d => d.Plate));
    }

    private async Task<DriverCalls> AsAsync(TestAccount account) => new(_client, await AuthTestData.SignInAsync(_client, account));

    private async Task<int> CountAsync(string query) => (await _user.ReadAsync<PagedResponse<VehicleSummaryResponse>>($"/api/vehicles{query}")).Total;

    private static async Task<IReadOnlyList<TodoResponse>> TodosAsync(DriverCalls caller) =>
        (await caller.ReadAsync<PagedResponse<TodoResponse>>("/api/todos")).Items;

    private async Task<Guid> AddVehicleAsync(string plate)
    {
        var id = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantA, plate);
        Assert.Equal(HttpStatusCode.Created, await AddRecordAsync(_admin, id));
        return id;
    }

    // Expired before today, whenever the tests run.
    private static Task<HttpStatusCode> AddRecordAsync(DriverCalls caller, Guid vehicle) =>
        caller.StatusAsync(HttpMethod.Post, $"/api/vehicles/{vehicle}/records", new { obligationCode = "wof", issuedOn = "2026-06-01", expiryDate = "2026-12-01" });

    private static Task<HttpStatusCode> AddReadingAsync(DriverCalls caller, Guid vehicle, int readingKm) =>
        caller.StatusAsync(HttpMethod.Post, $"/api/vehicles/{vehicle}/odometer-readings", new { readingKm });

    private static Task<HttpStatusCode> CloseAsync(DriverCalls caller, TodoResponse todo, string action) =>
        caller.StatusAsync(HttpMethod.Post, $"/api/todos/{todo.Id}/{action}", new { rowVersion = todo.RowVersion });

    private Task<RoleResponse> CreateRoleAsync(string name, string vehicleScope, params string[] permissions) =>
        _admin.ReadAsync<RoleResponse>(
            "/api/roles", HttpMethod.Post, new { name, vehicleScope, permissions = permissions.Length > 0 ? permissions : ["vehicle:read"] });

    private async Task GiveAsync(params Guid[] roles)
    {
        var user = await _admin.ReadAsync<UserResponse>($"/api/users/{_account.Id}");
        await _admin.ReadAsync<UserResponse>($"/api/users/{_account.Id}", HttpMethod.Put, new { displayName = user.DisplayName, roles, rowVersion = user.RowVersion });
    }

    private async Task UserAsync(string action)
    {
        var user = await _admin.ReadAsync<UserResponse>($"/api/users/{_account.Id}");
        await _admin.ReadAsync<UserResponse>($"/api/users/{_account.Id}/{action}", HttpMethod.Post, new { rowVersion = user.RowVersion });
    }
}
