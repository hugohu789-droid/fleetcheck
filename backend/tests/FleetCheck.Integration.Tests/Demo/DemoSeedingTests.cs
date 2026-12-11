using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Demo;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Integration.Tests.Demo;

/// <summary>
/// Demo organisations and accounts (FR-A4): with demo mode on, the API writes organisations A and B with an
/// Org Admin and an Org User each, all flagged is_demo, at start-up, and no platform user (the Super Admin is
/// FleetAdmin, from secrets); each signs in with the public demo password and has its role. A second start writes
/// nothing more, also on a database the old version seeded with its public Super Admin, and the seed is all or
/// nothing. GET /api/auth/demo-accounts lists the four accounts in demo mode only. Each test runs on a
/// database of its own, migrated first, because the demo emails are fixed.
/// </summary>
public sealed class DemoSeedingTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DemoAccount[] _organisationAccounts = [.. DemoAccounts.All];

    [Fact]
    public async Task DemoModeWritesTwoOrganisationsWithAnAdminAndAUserEachAndNoPlatformUser()
    {
        var database = await NewDatabaseAsync();

        await using var _ = await StartAsync(database, demoEnabled: true);

        var users = await QueryAsync(database, "SELECT u.email, u.is_demo, t.name, u.tenant_id FROM app_user u JOIN tenant t ON t.id = u.tenant_id");
        Assert.Equal(_organisationAccounts.Select(a => a.Email).Order(), users.Select(u => (string)u[0]).Order());
        Assert.All(users, u => Assert.True((bool)u[1]));
        foreach (var user in users)
        {
            Assert.Equal(_organisationAccounts.Single(a => a.Email == (string)user[0]).Organisation, (string)user[2]);
        }

        // One organisation each for A and B, so A's two users share a tenant and B's are in another.
        Assert.Equal(2, users.Select(u => (Guid)u[3]).Distinct().Count());
        Assert.Equal(new[] { DemoAccounts.OrganisationA, DemoAccounts.OrganisationB }.Order(), (await QueryAsync(database, "SELECT name FROM tenant ORDER BY name")).Select(r => (string)r[0]));

        // FR-A4: no platform user is seeded with a password.
        Assert.Equal(4, DemoAccounts.All.Count);
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task EveryDemoAccountSignsInWithThePublicPasswordAndHasItsRole()
    {
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: true);
        using var client = factory.CreateClient();

        foreach (var account in DemoAccounts.All)
        {
            using var login = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = account.Email, password = DemoAccounts.Password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var token = (await login.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;

            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/auth/me", UriKind.Relative));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var me = await client.SendAsync(request);
            var user = (await me.Content.ReadFromJsonAsync<SignedInUserResponse>())!;
            Assert.Equal([account.RoleCode], user.Roles);
            Assert.Equal(SystemRoles.All.Single(r => r.Code == account.RoleCode).Permissions.Order(), user.Permissions.Order());
            Assert.Equal(account.Organisation, user.OrganisationName);
            Assert.True(user.IsDemo);
            Assert.False(user.IsPlatformUser);
        }
    }

    [Fact]
    public async Task ASecondStartWritesNothingMore()
    {
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        // The second start finds the demo data and skips the seed; it does not try again and fail on the
        // unique email index, which would also leave the counts unchanged.
        var logs = new CapturingLoggerProvider();
        await using (await StartAsync(database, demoEnabled: true, logs))
        {
        }

        Assert.Contains("Demo data: already there", logs.Messages);
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.Contains("Demo", StringComparison.Ordinal));
        Assert.Equal(2L, await CountAsync(database, "tenant"));
        Assert.Equal(4L, await CountAsync(database, "app_user"));
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task EachDemoOrganisationGetsAFewVehiclesOnceAlsoOnADatabaseSeededBeforeVehiclesExisted()
    {
        // specs/vehicles.md, Demo v1, part 1: a few vehicles per shared test organisation, so the pages show data.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        var perOrganisation = "SELECT t.name, count(*) FROM vehicle v JOIN tenant t ON t.id = v.tenant_id GROUP BY t.name ORDER BY t.name";
        var first = (await QueryAsync(database, perOrganisation)).Select(r => ((string)r[0], (long)r[1])).ToList();
        Assert.Equal([DemoAccounts.OrganisationB, DemoAccounts.OrganisationA], first.Select(r => r.Item1));
        Assert.All(first, r => Assert.InRange(r.Item2, 2L, 10L));
        Assert.True(await CountAsync(database, "compliance_record") > 0);
        Assert.True(await CountAsync(database, "odometer_reading") > 0);

        // Their due items are calculated at once (specs/compliance-engine.md, Demo v1), not at the daily job's next run.
        Assert.Equal(0L, (long)(await QueryAsync(database, "SELECT count(*) FROM vehicle v WHERE NOT EXISTS (SELECT 1 FROM due_item d WHERE d.vehicle_id = v.id)")).Single()[0]);

        // A second start adds nothing.
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(first, (await QueryAsync(database, perOrganisation)).Select(r => ((string)r[0], (long)r[1])));

        // The live site's database was seeded before vehicles existed: its organisations get them at the next start.
        await ExecuteAsync(database, "DELETE FROM todo; DELETE FROM due_item; DELETE FROM odometer_reading; DELETE FROM compliance_record; DELETE FROM vehicle;");
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        Assert.Equal(first, (await QueryAsync(database, perOrganisation)).Select(r => ((string)r[0], (long)r[1])));
    }

    [Fact]
    public async Task ADatabaseTheOldVersionSeededWritesNothingMore()
    {
        // The live site: the four accounts and the old public Super Admin, which the old version wrote last as its
        // marker. The new marker is the organisation users, so the seed skips and no second set is tried.
        var database = await NewDatabaseAsync();
        await using (await StartAsync(database, demoEnabled: true))
        {
        }

        await ExecuteAsync(
            database,
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, is_demo, created_at, updated_at)
            VALUES (@user, 'superadmin@demo.fleetcheck.test', 'Sam Super Admin', 'hash', 'Active', true, now(), now());
            """,
            new NpgsqlParameter("user", Guid.CreateVersion7()));

        var logs = new CapturingLoggerProvider();
        await using (await StartAsync(database, demoEnabled: true, logs))
        {
        }

        Assert.Contains("Demo data: already there", logs.Messages);
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.Contains("Demo", StringComparison.Ordinal));
        Assert.Equal(2L, await CountAsync(database, "tenant"));
        Assert.Equal(4L, await CountAsync(database, "app_user"));
        Assert.Equal(1L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task WithDemoModeOffNothingIsWritten()
    {
        var database = await NewDatabaseAsync();

        await using var _ = await StartAsync(database, demoEnabled: false);

        Assert.Equal(0L, await CountAsync(database, "tenant"));
        Assert.Equal(0L, await CountAsync(database, "app_user"));
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task ASeedThatFailsHalfwayLeavesNothingBehindAndTheApiStillStarts()
    {
        // B's Org User's email already belongs to another organisation's user, so the save of B's users
        // fails on the unique email index, after A and its users and organisation B were written.
        var database = await NewDatabaseAsync();
        var lastOrganisationEmail = _organisationAccounts[^1].Email;
        await ExecuteAsync(
            database,
            """
            INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@tenant, 'Existing organisation', now(), now());
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@user, @tenant, @email, 'Existing user', 'hash', 'Active', now(), now());
            """,
            new("tenant", Guid.CreateVersion7()), new("user", Guid.CreateVersion7()), new("email", lastOrganisationEmail));

        await using var factory = await StartAsync(database, demoEnabled: true);

        Assert.Equal(1L, await CountAsync(database, "tenant"));
        Assert.Equal(1L, await CountAsync(database, "app_user"));
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
        using var client = factory.CreateClient();
        using var health = await client.GetAsync(new Uri("/api/health", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task ADemoOrganisationEmailHeldByAPlatformUserStopsTheSeed()
    {
        // Emails are unique across both user tables (SPEC 3.2); no index spans them, so the seeder checks.
        var database = await NewDatabaseAsync();
        await ExecuteAsync(
            database,
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@user, @email, 'Existing platform user', 'hash', 'Active', now(), now());
            """,
            new("user", Guid.CreateVersion7()), new("email", _organisationAccounts[0].Email));

        await using var _ = await StartAsync(database, demoEnabled: true);

        Assert.Equal(0L, await CountAsync(database, "tenant"));
        Assert.Equal(1L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task TheLoginPageListsTheFourDemoAccountsWithThePublicPassword()
    {
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accounts = (await response.Content.ReadFromJsonAsync<List<DemoAccountResponse>>())!;
        Assert.Equal(DemoAccounts.All.Select(a => a.Email), accounts.Select(a => a.Email));
        Assert.All(accounts, a => Assert.Equal(DemoAccounts.Password, a.Password));
        Assert.Equal(
            ["Organisation Admin", "Organisation User", "Organisation Admin", "Organisation User"],
            accounts.Select(a => a.Role));
        Assert.Equal([DemoAccounts.OrganisationA, DemoAccounts.OrganisationA, DemoAccounts.OrganisationB, DemoAccounts.OrganisationB], accounts.Select(a => a.Organisation));
    }

    [Fact]
    public async Task WithDemoModeOffTheDemoAccountsAreNotListed()
    {
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: false);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task DemoModeIsOffByDefault()
    {
        // A deployment that does not turn demo mode on must not seed accounts with a public password.
        var database = await NewDatabaseAsync();
        await using var factory = await StartAsync(database, demoEnabled: null);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/demo-accounts", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    // A new, migrated database in the class's container.
    private async Task<string> NewDatabaseAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"demo_{Guid.NewGuid():N}" };
        await using (var connection = new NpgsqlConnection(postgres.ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {builder.Database}", connection);
            await create.ExecuteNonQueryAsync();
        }

        await using var factory = new ApiFactory(builder.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        return builder.ConnectionString;
    }

    // Starts the API, which seeds during start-up when demo mode is on; returns it for requests.
    private static Task<ApiFactory> StartAsync(string database, bool? demoEnabled, ILoggerProvider? logs = null)
    {
        var factory = new ApiFactory(
            database,
            services =>
            {
                if (logs is not null)
                {
                    services.AddSingleton(logs);
                }
            },
            demoEnabled: demoEnabled);
        _ = factory.Services;
        return Task.FromResult(factory);
    }

    private static async Task<long> CountAsync(string database, string table) =>
        (long)(await QueryAsync(database, $"SELECT count(*) FROM {table}"))[0][0];

    private static async Task<List<object[]>> QueryAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<object[]>();
        while (await reader.ReadAsync())
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }

        return rows;
    }

    private static async Task ExecuteAsync(string database, string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }
}
