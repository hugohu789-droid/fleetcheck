using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Roles;
using FleetCheck.Integration.Tests.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Demo;

/// <summary>
/// specs/demo-data.md, "Limits of the public demo": what the shared Driver reaches, that a public demo keeps no file
/// whatever its settings, that a database seeded before the Driver existed gets that account, and that without demo mode
/// nothing is reset. Each test has a database of its own, because the demo emails are fixed.
/// </summary>
public sealed class DemoLimitsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _driverEmail = "driver.a@demo.fleetcheck.test";
    private const string _kauriAdminEmail = "orgadmin.a@demo.fleetcheck.test";
    private const string _harbourAdminEmail = "orgadmin.b@demo.fleetcheck.test";

    [Fact]
    public async Task TheDriverSeesOneVehicleAndTheirFuelReachesTheAdminsTotalOnly()
    {
        var database = await NewDatabaseAsync();
        await using var factory = new ApiFactory(database, demoEnabled: true);
        using var client = factory.CreateClient();
        var driver = await SignInAsync(client, _driverEmail);
        var admin = await SignInAsync(client, _kauriAdminEmail);
        var otherOrganisation = await SignInAsync(client, _harbourAdminEmail);

        // The Driver's whole fleet is the ute assigned to them, also in the dashboard's counts.
        var vehicles = await ReadAsync(client, driver, "/api/vehicles?pageSize=50");
        Assert.Equal(["KFT202"], Plates(vehicles));
        var counts = (await ReadAsync(client, driver, "/api/dashboard")).GetProperty("complianceCounts");
        Assert.Equal(1, counts.EnumerateObject().Sum(c => c.Value.GetInt32()));

        var mine = vehicles.GetProperty("items")[0].GetProperty("id").GetGuid();
        var notMine = (await ReadAsync(client, admin, "/api/vehicles?search=KFT215")).GetProperty("items")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client, driver, $"/api/vehicles/{notMine}"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(client, otherOrganisation, $"/api/vehicles/{mine}"));
        foreach (var path in new[] { "/api/users", "/api/roles", "/api/drivers" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client, driver, path));
        }

        // Fuel for their vehicle is in the admin's total, to the cent, and in no other organisation's. The other vehicle is
        // not found, so nothing is written there.
        var before = await TotalAsync(client, admin);
        var othersBefore = await TotalAsync(client, otherOrganisation);
        var today = await TodayAsync(database);
        object Fuel(Guid vehicleId) => new { vehicleId, type = "fuel", date = today, amount = 96.45m, litres = 48.2m, paymentMethod = "company" };
        using (var refused = await SendAsync(client, HttpMethod.Post, driver, "/api/log-entries", JsonContent.Create(Fuel(notMine))))
        {
            Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        }

        using (var added = await SendAsync(client, HttpMethod.Post, driver, "/api/log-entries", JsonContent.Create(Fuel(mine))))
        {
            Assert.True(added.IsSuccessStatusCode, await added.Content.ReadAsStringAsync());
        }

        Assert.Equal(before + 96.45m, await TotalAsync(client, admin));
        Assert.Equal(96.45m, await TotalAsync(client, driver));
        Assert.Equal(othersBefore, await TotalAsync(client, otherOrganisation));
    }

    [Theory]
    [InlineData("Production", true, false)]
    [InlineData("Production", false, true)]
    [InlineData("Development", true, true)]
    public async Task APublicDemoTakesNoFileWhateverFolderIsSet(string environment, bool demo, bool kept)
    {
        using var files = new FileTestData();
        var database = await NewDatabaseAsync();
        await using (new ApiFactory(database, demoEnabled: true).Started())
        {
            // The accounts and vehicles, also for the start without demo mode.
        }

        await using var factory = new ApiFactory(database, environment: environment, demoEnabled: demo, settings: files.Settings);
        using var client = factory.CreateClient();
        var admin = await SignInAsync(client, _kauriAdminEmail);
        var me = await ReadAsync(client, admin, "/api/auth/me");
        Assert.Equal((kept, demo), (me.GetProperty("filesEnabled").GetBoolean(), me.GetProperty("demoMode").GetBoolean()));

        var vehicle = (await ReadAsync(client, admin, "/api/vehicles")).GetProperty("items")[0].GetProperty("id").GetGuid();
        using var form = FileTestData.PhotoForm(FileTestData.Jpeg, FileTestData.Jpeg);
        using var upload = await SendAsync(client, HttpMethod.Post, admin, $"/api/vehicles/{vehicle}/files", form);

        Assert.Equal(kept, upload.IsSuccessStatusCode);
        Assert.Equal(kept ? 2 : 0, files.Kept.Count);
        if (!kept)
        {
            Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        }
    }

    [Fact]
    public async Task ADatabaseSeededBeforeTheDriverExistedGetsThatAccountInItsOrganisationOnly()
    {
        // A customer organisation, older than the demo ones so that it is read first, with its own copy of the Driver role
        // and a user who is no demo account: the account with the public password must never be written there.
        var database = await NewDatabaseAsync();
        var customer = await AddCustomerAsync(database);
        await using (new ApiFactory(database, demoEnabled: true).Started())
        {
        }

        await ExecuteAsync(
            database,
            $"""
            UPDATE driver SET user_id = NULL, licence_expires_on = NULL WHERE user_id = (SELECT id FROM app_user WHERE email = '{_driverEmail}');
            DELETE FROM user_role WHERE app_user_id = (SELECT id FROM app_user WHERE email = '{_driverEmail}');
            DELETE FROM app_user WHERE email = '{_driverEmail}';
            """);

        await using var factory = new ApiFactory(database, demoEnabled: true);
        using var client = factory.CreateClient();
        var driver = await SignInAsync(client, _driverEmail);

        Assert.Equal(["KFT202"], Plates(await ReadAsync(client, driver, "/api/vehicles")));
        Assert.Equal(
            DemoAccounts.OrganisationA,
            await ScalarAsync(database, $"SELECT string_agg(t.name, ',') FROM app_user u JOIN tenant t ON t.id = u.tenant_id WHERE u.email = '{_driverEmail}'"));
        Assert.Equal("fleet@customer.example.com", await ScalarAsync(database, $"SELECT string_agg(email, ',') FROM app_user WHERE tenant_id = '{customer}'"));
    }

    [Fact]
    public async Task AVisitorsUserWithTheDriversEmailIsLeftAloneAndNotLinked()
    {
        // Before the account existed, a visitor could give a user of theirs this email. The start keeps that user as it
        // is, and the demo driver stays without a user.
        var database = await NewDatabaseAsync();
        await using (new ApiFactory(database, demoEnabled: true).Started())
        {
        }

        await ExecuteAsync(
            database,
            $"""
            UPDATE app_user SET is_demo = false, display_name = 'A visitor' WHERE email = '{_driverEmail}';
            UPDATE vehicle SET created_at = created_at - interval '30 days';
            """);

        await using (new ApiFactory(database, demoEnabled: true).Started())
        {
        }

        Assert.Equal("A visitor", await ScalarAsync(database, $"SELECT string_agg(display_name, ',') FROM app_user WHERE email = '{_driverEmail}'"));
        Assert.Equal("0", await ScalarAsync(database, $"SELECT count(*)::text FROM driver d JOIN app_user u ON u.id = d.user_id WHERE u.email = '{_driverEmail}'"));
        // The vehicles were written again, so the link was looked for.
        Assert.Equal("0", await ScalarAsync(database, "SELECT count(*)::text FROM vehicle WHERE created_at < now() - interval '20 days'"));
    }

    [Fact]
    public async Task WithoutDemoModeNothingIsResetOrListed()
    {
        // A seed older than 7 days and a visitor's change: both make a start in demo mode write the data again.
        var database = await NewDatabaseAsync();
        await using (new ApiFactory(database, demoEnabled: true).Started())
        {
        }

        await ExecuteAsync(
            database,
            "UPDATE vehicle SET created_at = created_at - interval '30 days'; UPDATE vehicle SET model = 'Changed', updated_by = (SELECT id FROM app_user LIMIT 1) WHERE plate = 'KFT215';");
        const string Ids = "SELECT string_agg(id::text || model, ',' ORDER BY id) FROM vehicle";
        var before = await ScalarAsync(database, Ids);

        await using (var factory = new ApiFactory(database, demoEnabled: false))
        {
            using var client = factory.CreateClient();
            using var accounts = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));
            Assert.Equal(HttpStatusCode.NotFound, accounts.StatusCode);
        }

        Assert.Equal(before, await ScalarAsync(database, Ids));
    }

    private static string[] Plates(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(v => v.GetProperty("plate").GetString()!)];

    private static async Task<decimal> TotalAsync(HttpClient client, string token) =>
        (await ReadAsync(client, token, "/api/log-entries?menu=costs")).GetProperty("totalAmount").GetDecimal();

    private static async Task<string> SignInAsync(HttpClient client, string email)
    {
        using var login = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password = DemoAccounts.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, HttpMethod.Get, token, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, HttpMethod.Get, token, path);
        return response.StatusCode;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string token, string path, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<string> TodayAsync(string database) =>
        (await ScalarAsync(database, "SELECT to_char(now() AT TIME ZONE 'Pacific/Auckland', 'YYYY-MM-DD')"))!;

    private async Task<string> NewDatabaseAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"demo_{Guid.NewGuid():N}" };
        await ExecuteAsync(postgres.ConnectionString, $"CREATE DATABASE {builder.Database}");
        await using var factory = new ApiFactory(builder.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        return builder.ConnectionString;
    }

    private static async Task<Guid> AddCustomerAsync(string database)
    {
        var tenant = Guid.CreateVersion7();
        await ExecuteAsync(
            database,
            $"""
            INSERT INTO tenant (id, name, created_at, updated_at) VALUES ('{tenant}', 'Customer Ltd', now(), now());
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, is_demo, created_at, updated_at)
            VALUES ('{Guid.CreateVersion7()}', '{tenant}', 'fleet@customer.example.com', 'Customer Admin', 'hash', 'Active', false, now(), now());
            """);
        await using var factory = new ApiFactory(database);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        using (TenantScope.For(tenant))
        {
            await db.CopyRoleTemplatesAsync(CancellationToken.None);
            await db.SaveChangesAsync();
        }

        return tenant;
    }

    private static async Task<string?> ScalarAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (string?)await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

file static class Starting
{
    /// <summary>Starts the API, which writes the demo data while it starts.</summary>
    public static ApiFactory Started(this ApiFactory factory)
    {
        _ = factory.Services;
        return factory;
    }
}
