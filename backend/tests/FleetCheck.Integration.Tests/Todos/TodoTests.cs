using System.Net;
using System.Text.Json.Nodes;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Application.Todos;
using FleetCheck.Application.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Todos;

/// <summary>
/// specs/todos.md, Demo v1, against the API and PostgreSQL: to-dos made, updated and closed with the due items
/// (criteria 1 and 2), done and dismiss with their row version (criterion 3), and who sees them. "Today" is fixed at
/// 12 December 2026 (see ComplianceTests).
/// </summary>
public sealed class TodoTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task AWofFallingDueSoonGetsOneOpenTodoAndRecalculatingMakesNoSecond()
    {
        var vehicle = await CreateAsync("TODO1");
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-05", "2027-01-05", null);

        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.Equal(
            ("WoF due 5 January 2027 for TODO1", "due_item", "normal", "open", new DateOnly(2027, 1, 5), (DateTimeOffset?)null),
            (todo.Title, todo.Source, todo.Priority, todo.Status, todo.DueDate, todo.CompletedAt));
        Assert.Equal(new TodoVehicleResponse(vehicle.Id, "TODO1", false), todo.Vehicle);
        Assert.Null(todo.Assignee);

        await RunDailyAsync();
        await RunDailyAsync();

        Assert.Equal(todo.Id, Assert.Single(await OpenOfAsync(vehicle.Id)).Id);
    }

    [Fact]
    public async Task AddingAWofRecordThatMeetsTheItemClosesItsTodo()
    {
        var vehicle = await CreateAsync("TODO2");
        await AddRecordAsync(vehicle.Id, "wof", "2025-12-01", "2026-12-01", null);
        var overdue = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.Equal("high", overdue.Priority); // An overdue WoF makes the vehicle not road legal.

        // The demo story's step 2: the new WoF is entered.
        await AddRecordAsync(vehicle.Id, "wof", "2026-12-12", "2027-12-12", null);

        Assert.Empty(await OpenOfAsync(vehicle.Id));
        var done = Assert.Single((await TodoCalls.ListAsync(_client, _token, "?status=done&pageSize=100")).Items, t => t.Id == overdue.Id);
        Assert.Equal(("done", (TodoPersonResponse?)null), (done.Status, done.CompletedBy));
        Assert.NotNull(done.CompletedAt);
    }

    [Fact]
    public async Task ATodoFollowsItsItemAsTheDaysPass()
    {
        var vehicle = await CreateAsync("TODO3");
        await AddRecordAsync(vehicle.Id, "rego", "2026-01-01", "2026-12-31", null);
        Assert.Equal("normal", Assert.Single(await OpenOfAsync(vehicle.Id)).Priority);

        _today.Date = new DateOnly(2027, 1, 1);
        await RunDailyAsync();

        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.Equal(("high", "Registration due 31 December 2026 for TODO3"), (todo.Priority, todo.Title));
    }

    [Theory]
    [InlineData("done", "done")]
    [InlineData("dismiss", "dismissed")]
    public async Task APersonClosesATodoWithItsRowVersion(string action, string status)
    {
        var vehicle = await CreateAsync("CLS" + action.Length);
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-05", "2027-01-05", null);
        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));

        using var response = await TodoCalls.CloseAsync(_client, _token, todo.Id, action, todo.RowVersion);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var closed = await TodoCalls.ReadAsync(response);
        Assert.Equal((status, _data.OrgAdminA.Id), (closed.Status, closed.CompletedBy?.Id));
        Assert.NotNull(closed.CompletedAt);
        Assert.NotEqual(todo.RowVersion, closed.RowVersion);
        Assert.Empty(await OpenOfAsync(vehicle.Id));
    }

    [Fact]
    public async Task AStaleRowVersionOrAClosedTodoGets409()
    {
        var vehicle = await CreateAsync("STALE1");
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-05", "2027-01-05", null);
        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));

        using var stale = await TodoCalls.CloseAsync(_client, _token, todo.Id, "done", todo.RowVersion + 1);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("urn:fleetcheck:problem:row-changed", (await UserCalls.ReadJsonAsync(stale)).GetProperty("type").GetString());
        Assert.Single(await OpenOfAsync(vehicle.Id));

        using var first = await TodoCalls.CloseAsync(_client, _token, todo.Id, "dismiss", todo.RowVersion);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var dismissed = await TodoCalls.ReadAsync(first);

        // Closed already: with the old version, and with the new one.
        using var again = await TodoCalls.CloseAsync(_client, _token, todo.Id, "done", todo.RowVersion);
        using var closed = await TodoCalls.CloseAsync(_client, _token, todo.Id, "done", dismissed.RowVersion);
        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Conflict), (again.StatusCode, closed.StatusCode));
    }

    [Fact]
    public async Task ADismissedTodoIsNotReopenedForTheSameDueDateButANewDateGetsANewOne()
    {
        var vehicle = await CreateAsync("DISM1");
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-05", "2027-01-05", null);
        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));
        using (var dismiss = await TodoCalls.CloseAsync(_client, _token, todo.Id, "dismiss", todo.RowVersion))
        {
            Assert.Equal(HttpStatusCode.OK, dismiss.StatusCode);
        }

        // Overdue later, same due date: still none open.
        _today.Date = new DateOnly(2027, 1, 10);
        await RunDailyAsync();
        Assert.Empty(await OpenOfAsync(vehicle.Id));

        // A WoF with another expiry that is also due: a new to-do.
        await AddRecordAsync(vehicle.Id, "wof", "2026-02-01", "2027-02-01", null);
        var next = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.Equal(new DateOnly(2027, 2, 1), next.DueDate);
    }

    [Fact]
    public async Task ArchivingAVehicleDismissesItsOpenTodos()
    {
        var vehicle = await CreateAsync("ARCH1", "off_road");
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-05", "2027-01-05", null);
        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));
        var current = await GetVehicleAsync(vehicle.Id);

        using var archive = await VehicleTestData.SendAsync(
            _client, _token, HttpMethod.Post, $"/api/vehicles/{vehicle.Id}/status",
            new JsonObject { ["operationalStatus"] = "archived", ["rowVersion"] = current.RowVersion });
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);

        Assert.Empty(await OpenOfAsync(vehicle.Id));
        var dismissed = Assert.Single((await TodoCalls.ListAsync(_client, _token, "?status=dismissed&pageSize=100")).Items, t => t.Id == todo.Id);
        Assert.Null(dismissed.CompletedBy);
    }

    [Fact]
    public async Task ADistanceOnlyRucTodoFollowsTheReadingsAndIsDismissedWhenRucNoLongerApplies()
    {
        var vehicle = await CreateAsync("RUC1");
        await AddRecordAsync(vehicle.Id, "ruc", "2026-11-01", null, 250_000);

        // Within the due-soon distance of the end reading: a to-do dated the day it opened (no due date to use).
        await AddReadingAsync(vehicle.Id, 249_500);
        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.Equal(("RUC due at 250,000 km for RUC1", "normal", new DateOnly(2026, 12, 12)), (todo.Title, todo.Priority, todo.DueDate));

        // Past the end reading on a later day: the same to-do, still dated the day it opened.
        _today.Date = new DateOnly(2026, 12, 20);
        await AddReadingAsync(vehicle.Id, 250_100);
        var followed = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.Equal((todo.Id, "normal", new DateOnly(2026, 12, 12)), (followed.Id, followed.Priority, followed.DueDate));

        // A petrol vehicle pays no RUC: the item is gone without being met, so the system dismisses the to-do.
        var current = await GetVehicleAsync(vehicle.Id);
        var body = VehicleTestData.VehicleBody("RUC1", current.RowVersion);
        body["fuelType"] = "petrol";
        using var edit = await VehicleTestData.SendAsync(_client, _token, HttpMethod.Put, $"/api/vehicles/{vehicle.Id}", body);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        Assert.Empty(await OpenOfAsync(vehicle.Id));
        var dismissed = Assert.Single((await TodoCalls.ListAsync(_client, _token, "?status=dismissed&pageSize=100")).Items, t => t.Id == todo.Id);
        Assert.Null(dismissed.CompletedBy);

        // Diesel again: the same limit is due again, and the system's dismissal holds nothing back, so a new to-do.
        current = await GetVehicleAsync(vehicle.Id);
        body = VehicleTestData.VehicleBody("RUC1", current.RowVersion);
        using var back = await VehicleTestData.SendAsync(_client, _token, HttpMethod.Put, $"/api/vehicles/{vehicle.Id}", body);
        Assert.Equal(HttpStatusCode.OK, back.StatusCode);

        var again = Assert.Single(await OpenOfAsync(vehicle.Id));
        Assert.NotEqual(todo.Id, again.Id);
        Assert.Equal(new DateOnly(2026, 12, 20), again.DueDate);
    }

    [Fact]
    public async Task TheListFiltersAndSorts()
    {
        var late = await CreateAsync("SORT1");
        await AddRecordAsync(late.Id, "rego", "2026-01-01", "2026-12-01", null); // Overdue registration: high.
        var soon = await CreateAsync("SORT2");
        await AddRecordAsync(soon.Id, "wof", "2026-01-02", "2026-12-20", null); // Due soon: normal.

        string Titles(PagedResponse<TodoResponse> page) =>
            string.Join(", ", page.Items.Where(t => t.Vehicle!.Plate.StartsWith("SORT", StringComparison.Ordinal)).Select(t => t.Vehicle!.Plate));

        Assert.Equal("SORT1, SORT2", Titles(await TodoCalls.ListAsync(_client, _token, "?pageSize=100")));
        Assert.Equal("SORT2, SORT1", Titles(await TodoCalls.ListAsync(_client, _token, "?pageSize=100&sort=-dueDate")));
        Assert.Equal("SORT1, SORT2", Titles(await TodoCalls.ListAsync(_client, _token, "?pageSize=100&sort=priority")));
        Assert.Equal("SORT2", Titles(await TodoCalls.ListAsync(_client, _token, "?pageSize=100&priority=normal")));
        Assert.Equal(string.Empty, Titles(await TodoCalls.ListAsync(_client, _token, "?pageSize=100&status=done")));
    }

    [Theory]
    [InlineData("?status=closed")]
    [InlineData("?priority=urgent")]
    [InlineData("?sort=title")]
    [InlineData("?pageSize=101")]
    [InlineData("?page=0")]
    public async Task ABadQueryGets400(string query)
    {
        using var response = await UserCalls.GetAsync(_client, _token, $"/api/todos{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ClosingWithoutARowVersionGets400()
    {
        using var response = await VehicleTestData.SendAsync(_client, _token, HttpMethod.Post, $"/api/todos/{Guid.CreateVersion7()}/done", new JsonObject());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnOrgUserSeesEveryTodoAndClosesOnlyThoseOfTheirVehicles()
    {
        var vehicle = await CreateAsync("USR1");
        await AddRecordAsync(vehicle.Id, "wof", "2026-01-05", "2027-01-05", null);
        var todo = Assert.Single(await OpenOfAsync(vehicle.Id));
        var userToken = await AuthTestData.SignInAsync(_client, _data.OrgUserA);

        // The role reaches every vehicle, and closing needs vehicle:write or the vehicle (specs/roles-and-permissions.md, 3.6).
        var seen = (await TodoCalls.ListAsync(_client, userToken, "?pageSize=100")).Items.Single(t => t.Id == todo.Id);
        Assert.False(seen.Vehicle!.AssignedToMe);
        foreach (var action in new[] { "done", "dismiss" })
        {
            using var refused = await TodoCalls.CloseAsync(_client, userToken, todo.Id, action, todo.RowVersion);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        Assert.Equal(todo.RowVersion, Assert.Single(await OpenOfAsync(vehicle.Id)).RowVersion);

        var admin = new DriverCalls(_client, _token);
        var driver = await admin.LinkAsync(await admin.AddAsync("Oscar"), _data.OrgUserA.Id);
        await admin.AssignAsync(vehicle.Id, driver.Id);
        using var done = await TodoCalls.CloseAsync(_client, userToken, todo.Id, "done", todo.RowVersion);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.True((await TodoCalls.ReadAsync(done)).Vehicle!.AssignedToMe);
        Assert.Empty(await OpenOfAsync(vehicle.Id));
    }

    [Fact]
    public async Task APlatformUserGets403()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.SuperAdmin);

        using var list = await UserCalls.GetAsync(_client, token, "/api/todos");
        using var done = await TodoCalls.CloseAsync(_client, token, Guid.CreateVersion7(), "done", 1);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (list.StatusCode, done.StatusCode));
    }

    private async Task<List<TodoResponse>> OpenOfAsync(Guid vehicleId) =>
        (await TodoCalls.ListAsync(_client, _token, "?pageSize=100")).Items.Where(t => t.Vehicle?.Id == vehicleId).ToList();

    private async Task RunDailyAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IComplianceRecalculation>().RunDailyAsync(CancellationToken.None);
    }

    // A light diesel commercial vehicle (VehicleTestData.VehicleBody): registration, WoF and RUC apply, all missing data.
    private async Task<VehicleResponse> CreateAsync(string plate, string status = "in_service")
    {
        var body = VehicleTestData.VehicleBody(plate);
        body["operationalStatus"] = status;
        using var response = await VehicleTestData.SendAsync(_client, _token, HttpMethod.Post, "/api/vehicles", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }

    private async Task AddRecordAsync(Guid id, string code, string issuedOn, string? expiryDate, int? endOdometerKm)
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

    private async Task AddReadingAsync(Guid id, int readingKm)
    {
        using var response = await VehicleTestData.SendAsync(
            _client, _token, HttpMethod.Post, $"/api/vehicles/{id}/odometer-readings", new JsonObject { ["readingKm"] = readingKm });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<VehicleResponse> GetVehicleAsync(Guid id)
    {
        using var response = await UserCalls.GetAsync(_client, _token, $"/api/vehicles/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await VehicleTestData.ReadVehicleAsync(response);
    }
}
