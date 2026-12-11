using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Dashboard;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Todos;
using FleetCheck.Integration.Tests.Users;
using FleetCheck.Integration.Tests.Vehicles;
using Npgsql;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 2, 3 and 7 for the dashboard and to-dos (specs/dashboard.md, Demo v1, criterion 3; specs/todos.md,
/// Demo v1, criterion 4): with A's real token, B's to-do, by its real ID and real row version, gets on done and dismiss
/// exactly the 404 a made-up ID gets and stays open; A's list and dashboard count none of B's vehicles or to-dos.
/// </summary>
public sealed class TodoTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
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

    [Theory]
    [InlineData("done")]
    [InlineData("dismiss")]
    public async Task AnotherOrganisationsTodoIs404LikeAMadeUpOneAndStaysOpen(string action)
    {
        var (todoId, rowVersion) = await AddOverdueTodoToBAsync("BTD" + action.Length);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var real = await TodoCalls.CloseAsync(_client, token, todoId, action, rowVersion);
        using var madeUp = await TodoCalls.CloseAsync(_client, token, Guid.CreateVersion7(), action, rowVersion);

        Assert.Equal(HttpStatusCode.NotFound, real.StatusCode);
        Assert.Equal(madeUp.StatusCode, real.StatusCode);
        Assert.Equal(
            (await UserCalls.ReadJsonAsync(madeUp)).GetProperty("title").GetString(),
            (await UserCalls.ReadJsonAsync(real)).GetProperty("title").GetString());
        Assert.Equal(("Open", rowVersion), await StateOfAsync(todoId));
    }

    [Fact]
    public async Task AsListAndDashboardHoldNoneOfBs()
    {
        var (todoId, _) = await AddOverdueTodoToBAsync("BLIST");
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        var todos = await TodoCalls.ListAsync(_client, token, "?pageSize=100");
        Assert.Empty(todos.Items);
        Assert.Equal(0, todos.Total);
        Assert.DoesNotContain((await TodoCalls.ListAsync(_client, token, "?pageSize=100&status=open&sort=priority")).Items, t => t.Id == todoId);

        using var response = await UserCalls.GetAsync(_client, token, "/api/dashboard");
        var dashboard = await response.Content.ReadFromJsonAsync<DashboardResponse>();
        Assert.Equal(new ComplianceCountsResponse(0, 0, 0, 0), dashboard!.ComplianceCounts);
        Assert.Equal(0, dashboard.NotRoadLegalCount);
        Assert.All(dashboard.DueByObligation, d => Assert.Equal((0, 0), (d.DueSoon, d.Overdue)));
        Assert.Empty(dashboard.Next30Days);

        // B's own Org Admin sees them, so the data is there to leak.
        var bToken = await AuthTestData.SignInAsync(_client, _data.OrgAdminB);
        Assert.Contains((await TodoCalls.ListAsync(_client, bToken, "?pageSize=100")).Items, t => t.Id == todoId);
    }

    // A vehicle of B with an expired registration, so the recalculation gives it an open to-do; its ID and row version.
    private async Task<(Guid Id, uint RowVersion)> AddOverdueTodoToBAsync(string plate)
    {
        var vehicle = await VehicleTestData.AddVehicleAsync(_factory, _data.TenantB, plate);
        await VehicleTestData.AddRecordAsync(
            _factory, _data.TenantB, new ComplianceRecord(vehicle, ObligationCode.Rego, new DateOnly(2019, 1, 1), new DateOnly(2020, 1, 1), null, null, null));
        var row = Assert.Single(await TestDatabases.QueryAsync(
            postgres.ConnectionString,
            "SELECT id, xmin::text::bigint FROM todo WHERE vehicle_id = @v AND status = 'Open'",
            new NpgsqlParameter("v", vehicle)));
        return ((Guid)row[0], (uint)(long)row[1]);
    }

    private async Task<(string Status, uint RowVersion)> StateOfAsync(Guid id)
    {
        var row = Assert.Single(await TestDatabases.QueryAsync(
            postgres.ConnectionString, "SELECT status, xmin::text::bigint FROM todo WHERE id = @id", new NpgsqlParameter("id", id)));
        return ((string)row[0], (uint)(long)row[1]);
    }
}
