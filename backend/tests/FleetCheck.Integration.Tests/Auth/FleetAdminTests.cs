using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// SPEC FR-A4, FleetAdmin: at start-up the API creates the Super Admin from two secrets, its email and initial
/// password, when no platform user has that email. Neither set creates nothing; only one set, or a bad value,
/// stops start-up. An existing platform user is never changed, an organisation user's email is never taken,
/// two starts together create one row, and no application log holds either secret. Each test runs on a
/// database of its own, migrated first, so it counts platform users from zero.
/// </summary>
public sealed class FleetAdminTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _email = "fleetadmin@fleetcheck-tests.example";

    // A new value per test run: no fixed password for a platform user appears in the repository (FR-A4).
    private readonly string _password = $"fa-{Guid.NewGuid():N}";

    [Theory]
    [InlineData(false)] // The settings are absent (tests, dotnet run).
    [InlineData(true)] // Both are present and empty, as compose.yaml passes them when the shell has none.
    public async Task NeitherSecretSetCreatesNothingAndTheApiStarts(bool presentButEmpty)
    {
        var database = await NewDatabaseAsync();
        var settings = presentButEmpty ? Secrets("", "") : new Dictionary<string, string>();

        await using var factory = Start(database, settings);

        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/api/health", UriKind.Relative))).StatusCode);
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task FleetAdminIsCreatedAsASuperAdminThatSignsInWithTheInitialPassword()
    {
        var database = await NewDatabaseAsync();

        await using var factory = Start(database, Secrets(_email, _password));

        var users = await QueryAsync(database, "SELECT id, email, display_name, is_demo, status FROM platform_user");
        var user = Assert.Single(users);
        Assert.Equal(_email, (string)user[1]);
        Assert.Equal("FleetAdmin", (string)user[2]);
        Assert.False((bool)user[3]);
        Assert.Equal("Active", (string)user[4]);

        using var client = factory.CreateClient();
        var token = await SignInAsync(client, _email, _password);
        using var me = await AuthTestData.GetMeAsync(client, token);
        var signedIn = (await me.Content.ReadFromJsonAsync<SignedInUserResponse>())!;
        Assert.True(signedIn.IsPlatformUser);
        Assert.Equal([SystemRoles.SuperAdmin], signedIn.Roles.Select(r => r.Code));
        Assert.False(signedIn.IsDemo);

        // FR-L1: the insert is audited, with no user (a system write).
        Assert.Equal(1L, (long)(await QueryAsync(database,
            $"SELECT count(*) FROM platform_audit_log WHERE entity_type = 'platform_user' AND entity_id = '{(Guid)user[0]}' AND acted_by IS NULL"))[0][0]);
    }

    [Fact]
    public async Task TheEmailIsTrimmedAndLowerCased()
    {
        var database = await NewDatabaseAsync();

        await using var _ = Start(database, Secrets("  FleetAdmin@FleetCheck-Tests.Example ", _password));

        Assert.Equal(_email, (string)Assert.Single(await QueryAsync(database, "SELECT email FROM platform_user"))[0]);
    }

    [Fact]
    public async Task AnExistingPlatformUserWithTheEmailIsNeverChanged()
    {
        var database = await NewDatabaseAsync();
        await using (Start(database, Secrets(_email, _password)))
        {
        }

        await ExecuteAsync(database, "UPDATE platform_user SET status = 'Disabled'");

        // A later start with another initial password neither resets the password nor re-enables the account.
        var other = $"fa-{Guid.NewGuid():N}";
        await using (Start(database, Secrets(_email, other)))
        {
        }

        Assert.Equal("Disabled", (string)Assert.Single(await QueryAsync(database, "SELECT status FROM platform_user"))[0]);
        await ExecuteAsync(database, "UPDATE platform_user SET status = 'Active'");
        await using var factory = Start(database, Secrets(_email, other));
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, _email, other)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, _email, _password)).StatusCode);
        Assert.Equal(1L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task AnOrganisationUsersEmailIsNotTakenAndTheErrorNamesNoSecret()
    {
        var database = await NewDatabaseAsync();
        await using (var setup = Start(database, []))
        {
            await using var scope = setup.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var hashing = scope.ServiceProvider.GetRequiredService<IPasswordHashing>();

            // Organisation B holds the user, so the check is shown to look across every organisation.
            db.Tenants.Add(new Tenant("Organisation A"));
            var b = new Tenant("Organisation B");
            db.Tenants.Add(b);
            await db.SaveChangesAsync();
            using (TenantScope.For(b.Id))
            {
                db.Add(new AppUser(_email, "Pat Organisation", hashing.Hash("not-relevant-here")));
                await db.SaveChangesAsync();
            }
        }

        var logs = new CapturingLoggerProvider();
        await using var _ = Start(database, Secrets(_email, _password), logs);

        Assert.Equal(0L, await CountAsync(database, "platform_user"));
        Assert.Single(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("FleetAdmin not created", StringComparison.Ordinal));
        AssertNoLogHolds(logs, _email, _password);
    }

    [Fact]
    public async Task TwoCreatorsAtOnceWriteOneRowAndNeitherFails()
    {
        var database = await NewDatabaseAsync();
        var logs = new CapturingLoggerProvider();
        await using var factory = Start(database, [], logs);
        await using var first = factory.Services.CreateAsyncScope();
        await using var second = factory.Services.CreateAsyncScope();
        var creators = new[] { first, second }.Select(s => s.ServiceProvider.GetRequiredService<IFleetAdminCreator>()).ToList();

        // The test keeps the table readable but not writable, so both pass the "no platform user has the email" check
        // and wait at their insert, as two replicas starting together can; the unique index then lets one win.
        await using var holder = new NpgsqlConnection(database);
        await holder.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await using (var lockTable = new NpgsqlCommand("LOCK TABLE platform_user IN SHARE MODE", holder, transaction))
        {
            await lockTable.ExecuteNonQueryAsync();
        }

        var running = creators.Select(c => Task.Run(() => c.CreateAsync(_email, _password, CancellationToken.None))).ToList();
        await TestDatabases.WaitForLockWaitsAsync(database, "INSERT INTO platform_user", count: 2);
        await transaction.CommitAsync();
        await Task.WhenAll(running);

        Assert.Equal(1L, await CountAsync(database, "platform_user"));
        Assert.Equal(1L, await CountAsync(database, "platform_user_role"));
        Assert.Single(logs.Entries, e => e.Level == LogLevel.Information && e.Message.Contains("created by another instance", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Error && e.Category.StartsWith("FleetCheck", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnotherActiveSuperAdminIsLoggedAsAWarning()
    {
        var database = await NewDatabaseAsync();
        await using (Start(database, Secrets("first@fleetcheck-tests.example", _password)))
        {
        }

        // The email secret changed: a second Super Admin is created (FR-A4), with a Warning.
        var logs = new CapturingLoggerProvider();
        await using var _ = Start(database, Secrets(_email, _password), logs);

        Assert.Equal(2L, await CountAsync(database, "platform_user"));
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("FleetAdmin created", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ADemoSuperAdminDoesNotCountAsAnotherSuperAdmin()
    {
        // The live site still has the public demo Super Admin when FleetAdmin is first created; that is expected,
        // not the changed-email case. Written as earlier versions seeded it: the seed no longer writes it (FR-A4).
        var database = await NewDatabaseAsync();
        await using (var setup = Start(database, []))
        {
            await using var scope = setup.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            var role = await db.Set<Role>().SingleAsync(r => r.Code == SystemRoles.SuperAdmin);
            var demo = new PlatformUser("superadmin@demo.fleetcheck.test", "Sam Super Admin", AuthTestData.Hash(AuthTestData.Password), isDemo: true);
            db.Add(demo);
            db.Add(new PlatformUserRole(demo.Id, role));
            await db.SaveChangesAsync();
        }

        var logs = new CapturingLoggerProvider();
        await using var _ = Start(database, Secrets(_email, _password), logs);

        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Information && e.Message.Contains("FleetAdmin created", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Message.Contains("FleetAdmin", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ADatabaseErrorIsLoggedWithNoSecretAndTheApiStillStarts()
    {
        var database = await NewDatabaseAsync();
        await ExecuteAsync(database, """
            CREATE FUNCTION refuse_insert() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused for the test'; END $$;
            CREATE TRIGGER refuse_insert BEFORE INSERT ON platform_user FOR EACH ROW EXECUTE FUNCTION refuse_insert();
            """);
        var logs = new CapturingLoggerProvider();

        await using var factory = Start(database, Secrets(_email, _password), logs);

        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/api/health", UriKind.Relative))).StatusCode);
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("FleetAdmin", StringComparison.Ordinal));
        AssertNoLogHolds(logs, _email, _password);
    }

    public static TheoryData<string, string, string> BadSecrets() => new()
    {
        // Only one set (the other absent, empty or only white space): set both or neither.
        { _email, "", "FleetAdmin:InitialPassword" },
        { "", "fa-only-a-password-set", "FleetAdmin:Email" },
        { _email, "   ", "FleetAdmin:InitialPassword" },
        // Not an email (UserFields.Email).
        { "fleetadmin.example", "fa-a-good-password", "FleetAdmin:Email" },
        { "a@b@example", "fa-a-good-password", "FleetAdmin:Email" },
        // The shared accounts' public domain, in any case and with spaces around it.
        { "fleetadmin@demo.fleetcheck.test", "fa-a-good-password", "FleetAdmin:Email" },
        { "  FleetAdmin@DEMO.FleetCheck.Test ", "fa-a-good-password", "FleetAdmin:Email" },
        // FR-A3's rules for a new password: 8 to 256 characters, no NUL (SPEC 7).
        { _email, "seven77", "FleetAdmin:InitialPassword" },
        { _email, new string('p', 257), "FleetAdmin:InitialPassword" },
        { _email, "fa-pass" + (char)0 + "word", "FleetAdmin:InitialPassword" },
    };

    [Theory]
    [MemberData(nameof(BadSecrets))]
    public async Task ABadOrHalfSetSecretStopsStartUpNamingTheSettingButNotTheValue(string email, string password, string setting)
    {
        var database = await NewDatabaseAsync();
        var factory = new ApiFactory(database, settings: Secrets(email, password));

        var failure = Assert.Throws<OptionsValidationException>(() => factory.Services);

        Assert.Contains(setting, failure.Message, StringComparison.Ordinal);
        foreach (var value in new[] { email.Trim(), password.Trim() }.Where(v => v.Length > 0))
        {
            Assert.DoesNotContain(value, failure.Message, StringComparison.OrdinalIgnoreCase);
        }

        await factory.DisposeAsync();
        Assert.Equal(0L, await CountAsync(database, "platform_user"));
    }

    [Fact]
    public async Task ThePasswordLimitsThemselvesAreAccepted()
    {
        var database = await NewDatabaseAsync();

        await using (Start(database, Secrets("eight@fleetcheck-tests.example", "8chars!!")))
        {
        }

        await using var _ = Start(database, Secrets(_email, new string('p', 256)));
        Assert.Equal(2L, await CountAsync(database, "platform_user"));
    }

    private static Dictionary<string, string> Secrets(string email, string password) => new()
    {
        ["FleetAdmin:Email"] = email,
        ["FleetAdmin:InitialPassword"] = password,
    };

    private static void AssertNoLogHolds(CapturingLoggerProvider logs, params string[] secrets)
    {
        foreach (var entry in logs.Entries)
        {
            foreach (var secret in secrets)
            {
                Assert.DoesNotContain(secret, $"{entry.Message}\n{entry.Exception}", StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    // Starts the API (start-up creates FleetAdmin before the first request) and returns it for requests.
    private static ApiFactory Start(string database, Dictionary<string, string> settings, ILoggerProvider? logs = null)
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
            settings: settings);
        _ = factory.Services;
        return factory;
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password });

    private static async Task<string> SignInAsync(HttpClient client, string email, string password)
    {
        using var response = await LoginAsync(client, email, password);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
    }

    // A new, migrated database in the class's container.
    private async Task<string> NewDatabaseAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"fleetadmin_{Guid.NewGuid():N}" };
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

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
