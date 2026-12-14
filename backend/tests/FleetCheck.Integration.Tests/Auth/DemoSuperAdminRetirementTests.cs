using System.Net;
using System.Net.Http.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// SPEC FR-A4, the old public Super Admin goes: at every start the API disables <c>superadmin@demo.fleetcheck.test</c>
/// and revokes its refresh tokens, once another active, non-demo Super Admin exists; never deleted, and nothing else
/// changes. A database error is logged and the API starts. Each test runs on a database of its own, with the old
/// account written as earlier versions seeded it, before the start under test.
/// </summary>
public sealed class DemoSuperAdminRetirementTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _oldEmail = "superadmin@demo.fleetcheck.test";
    private const string _fleetAdminEmail = "fleetadmin@fleetcheck-tests.example";

    // A new value per test run: no fixed password for a platform user appears in the repository (FR-A4).
    private readonly string _fleetAdminPassword = $"fa-{Guid.NewGuid():N}";

    [Fact]
    public async Task WithNoOtherSuperAdminTheOldOneIsKept()
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        await SignInOldAsync(database);

        var logs = new CapturingLoggerProvider();
        await using var factory = Start(database, [], logs);

        Assert.Equal("Active", await StatusAsync(database, old.Id));
        Assert.Equal(1L, await UnrevokedTokensAsync(database, old.Id));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        Assert.Equal(HttpStatusCode.OK, await LoginStatusAsync(client, _oldEmail, AuthTestData.Password));
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Information && e.Message.Contains("Old Super Admin kept", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OnceFleetAdminExistsTheOldOneIsDisabledAndSignedOutEverywhere()
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        var phone = await SignInOldAsync(database);
        await SignInOldAsync(database);

        // FleetAdmin is created and the old Super Admin retired in the same start, in that order.
        var logs = new CapturingLoggerProvider();
        await using (var factory = Start(database, FleetAdminSecrets(), logs))
        {
            using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
            Assert.Equal("Disabled", await StatusAsync(database, old.Id));
            Assert.Equal(0L, await UnrevokedTokensAsync(database, old.Id));
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginStatusAsync(client, _oldEmail, AuthTestData.Password));
            using var refresh = await RefreshCookie.RefreshAsync(client, phone.RefreshToken);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        // Nothing deleted; one audited update, by no user (FR-L1).
        Assert.Equal(2L, await TestDatabases.CountAsync(database, "SELECT count(*) FROM platform_user"));
        Assert.Equal(1L, await AuditedUpdatesAsync(database, old.Id));
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Information && e.Message.Contains($"Old Super Admin {old.Id} disabled; 2 refresh tokens revoked", StringComparison.Ordinal));
        AssertNoLogHolds(logs, _oldEmail, _fleetAdminEmail, _fleetAdminPassword);

        // A later start changes nothing more, and FleetAdmin's own session is left alone.
        Session fleetAdmin;
        await using (var factory = Start(database, FleetAdminSecrets()))
        {
            using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
            using var login = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email = _fleetAdminEmail, password = _fleetAdminPassword });
            fleetAdmin = await RefreshCookie.SessionFromAsync(login);
        }

        await using (var factory = Start(database, FleetAdminSecrets()))
        {
            using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
            using var refresh = await RefreshCookie.RefreshAsync(client, fleetAdmin.RefreshToken);
            Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        }

        Assert.Equal(1L, await AuditedUpdatesAsync(database, old.Id));
    }

    [Theory]
    [InlineData(true, "Active")] // A demo account's password is public: it does not count.
    [InlineData(false, "Disabled")] // A disabled one cannot sign in: it does not count.
    public async Task OnlyAnActiveNonDemoSuperAdminCountsAsAnother(bool isDemo, string status)
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        await using (var setup = Start(database, []))
        {
            var other = await AddSuperAdminAsync(setup, $"other-{Guid.NewGuid():N}@fleetcheck-tests.example", isDemo);
            await TestDatabases.ExecuteAsync(database, "UPDATE platform_user SET status = @status WHERE id = @id", new NpgsqlParameter("status", status), new NpgsqlParameter("id", other));
        }

        await using var _ = Start(database, []);

        Assert.Equal("Active", await StatusAsync(database, old.Id));
        Assert.Equal(0L, await AuditedUpdatesAsync(database, old.Id));
    }

    [Theory]
    [InlineData(false)] // Another active, non-demo platform user, but without the Super Admin role.
    [InlineData(true)] // Only the old account itself, no longer flagged as a demo account.
    public async Task AUserWithoutTheRoleAndTheOldAccountItselfDoNotCountAsAnother(bool onlyItself)
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        if (onlyItself)
        {
            await TestDatabases.ExecuteAsync(database, "UPDATE platform_user SET is_demo = false WHERE id = @id", new NpgsqlParameter("id", old.Id));
        }
        else
        {
            await using var setup = Start(database, []);
            var other = await AddSuperAdminAsync(setup, $"other-{Guid.NewGuid():N}@fleetcheck-tests.example", isDemo: false);
            await TestDatabases.ExecuteAsync(database, "DELETE FROM platform_user_role WHERE platform_user_id = @id", new NpgsqlParameter("id", other));
        }

        await using var _ = Start(database, []);

        Assert.Equal("Active", await StatusAsync(database, old.Id));
    }

    [Fact]
    public async Task ARefreshWaitingWhileTheAccountIsRetiredIsRefused()
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        var session = await SignInOldAsync(database);
        await using var factory = Start(database, []); // No other Super Admin yet: the start keeps the old one.
        await AddSuperAdminAsync(factory, _fleetAdminEmail, isDemo: false);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);

        // The test holds the token's row: the retirement takes the account's row, then waits for the token, and the
        // refresh, which has read the account as active, waits for the account's row.
        await using var holder = new NpgsqlConnection(database);
        await holder.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await using (var lockRow = new NpgsqlCommand("SELECT id FROM platform_refresh_token WHERE platform_user_id = @id FOR UPDATE", holder, transaction))
        {
            lockRow.Parameters.AddWithValue("id", old.Id);
            await lockRow.ExecuteScalarAsync();
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var retirement = Task.Run(() => scope.ServiceProvider.GetRequiredService<IDemoSuperAdminRetirement>().RetireAsync(CancellationToken.None));
        await TestDatabases.WaitForLockWaitsAsync(database, "FROM platform_refresh_token WHERE platform_user_id");
        var refreshing = RefreshCookie.RefreshAsync(client, session.RefreshToken);
        await TestDatabases.WaitForLockWaitsAsync(database, "FOR KEY SHARE");
        await transaction.CommitAsync();
        await retirement;
        using var refresh = await refreshing;

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal("Disabled", await StatusAsync(database, old.Id));
        Assert.Equal(0L, await UnrevokedTokensAsync(database, old.Id));
    }

    [Theory]
    [InlineData("")] // Not set.
    [InlineData("postgres://")] // Not a valid URL.
    [InlineData("Nonsense=1")] // Not a keyword Npgsql knows.
    [InlineData("Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2")] // Nothing listening.
    [InlineData("Host=no-such-host.invalid;Database=none;Username=none;Timeout=2")] // A name that does not resolve.
    public async Task WithNoUsableDatabaseItIsLoggedAndTheApiStarts(string connectionString)
    {
        var logs = new CapturingLoggerProvider();

        await using var factory = Start(connectionString, [], logs);

        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("Old Super Admin not retired: the database could not be reached", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFaultInTheCodeStopsTheStart()
    {
        // Not taken for a database that is down. No other start-up step runs here: each needs a setting this start lacks.
        await using var factory = new ApiFactory(
            "Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2",
            services => services.AddScoped<FleetCheckDbContext>(_ => throw new NotSupportedException("A fault in the code.")));

        Assert.Throws<NotSupportedException>(() => factory.Services);
    }

    [Fact]
    public async Task AnAlreadyDisabledOldSuperAdminHasALeftoverTokenRevoked()
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        await SignInOldAsync(database);
        await TestDatabases.ExecuteAsync(database, "UPDATE platform_user SET status = 'Disabled' WHERE id = @id", new NpgsqlParameter("id", old.Id));

        await using var _ = Start(database, FleetAdminSecrets());

        Assert.Equal(0L, await UnrevokedTokensAsync(database, old.Id));
        Assert.Equal("Disabled", await StatusAsync(database, old.Id));
        Assert.Equal(0L, await AuditedUpdatesAsync(database, old.Id)); // The account row itself is not written again.
    }

    [Fact]
    public async Task WithNoOldSuperAdminNothingHappensAndTheApiStarts()
    {
        var database = await TestDatabases.NewAsync(postgres, "retire");
        var logs = new CapturingLoggerProvider();

        await using var factory = Start(database, FleetAdminSecrets(), logs);

        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/api/health", UriKind.Relative))).StatusCode);
        Assert.Equal(1L, await TestDatabases.CountAsync(database, "SELECT count(*) FROM platform_user"));
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.StartsWith("FleetCheck", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TwoRetirementsAtOnceBothFinishAndDisableItOnce()
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        await SignInOldAsync(database);
        var logs = new CapturingLoggerProvider();
        await using var factory = Start(database, [], logs); // No other Super Admin yet: the start keeps the old one.
        await AddSuperAdminAsync(factory, _fleetAdminEmail, isDemo: false);

        // The test holds the account row, so both retirements wait for it, as two instances starting together can.
        await using var holder = new NpgsqlConnection(database);
        await holder.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await using (var lockRow = new NpgsqlCommand("SELECT id FROM platform_user WHERE id = @id FOR UPDATE", holder, transaction))
        {
            lockRow.Parameters.AddWithValue("id", old.Id);
            await lockRow.ExecuteScalarAsync();
        }

        await using var first = factory.Services.CreateAsyncScope();
        await using var second = factory.Services.CreateAsyncScope();
        var retirements = new[] { first, second }
            .Select(s => Task.Run(() => s.ServiceProvider.GetRequiredService<IDemoSuperAdminRetirement>().RetireAsync(CancellationToken.None)))
            .ToList();
        await TestDatabases.WaitForLockWaitsAsync(database, "FROM platform_user WHERE email", count: 2);
        await transaction.CommitAsync();
        await Task.WhenAll(retirements);

        Assert.Equal("Disabled", await StatusAsync(database, old.Id));
        Assert.Equal(0L, await UnrevokedTokensAsync(database, old.Id));
        Assert.Equal(1L, await AuditedUpdatesAsync(database, old.Id));
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.StartsWith("FleetCheck", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ADatabaseErrorIsLoggedWithNoEmailAndTheApiStillStarts()
    {
        var (database, old) = await DatabaseWithTheOldSuperAdminAsync();
        await TestDatabases.ExecuteAsync(database, """
            CREATE FUNCTION refuse_update() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused for the test'; END $$;
            CREATE TRIGGER refuse_update BEFORE UPDATE ON platform_user FOR EACH ROW EXECUTE FUNCTION refuse_update();
            """);
        var logs = new CapturingLoggerProvider();

        await using var factory = Start(database, FleetAdminSecrets(), logs);

        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/api/health", UriKind.Relative))).StatusCode);
        Assert.Equal("Active", await StatusAsync(database, old.Id));
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("Old Super Admin not retired", StringComparison.Ordinal));
        AssertNoLogHolds(logs, _oldEmail, _fleetAdminEmail, _fleetAdminPassword);
    }

    // A database of its own with the old Super Admin as earlier versions seeded it: is_demo, the Super Admin role,
    // and (here) the tests' password.
    private async Task<(string Database, TestAccount Old)> DatabaseWithTheOldSuperAdminAsync()
    {
        var database = await TestDatabases.NewAsync(postgres, "retire");
        await using var factory = Start(database, []);
        var id = await AddSuperAdminAsync(factory, _oldEmail, isDemo: true, displayName: "Sam Super Admin");
        return (database, new TestAccount(id, TenantId: null, _oldEmail, SystemRoles.SuperAdmin));
    }

    private static async Task<Guid> AddSuperAdminAsync(ApiFactory factory, string email, bool isDemo, string displayName = "Super Admin")
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var role = await db.Set<Role>().SingleAsync(r => r.Code == SystemRoles.SuperAdmin);
        var user = new PlatformUser(email, displayName, AuthTestData.Hash(AuthTestData.Password), isDemo);
        db.Add(user);
        db.Add(new PlatformUserRole(user.Id, role));
        await db.SaveChangesAsync();
        return user.Id;
    }

    // Signs the old Super Admin in on a start with no FleetAdmin, so it is not retired yet, and returns the session.
    private static async Task<Session> SignInOldAsync(string database)
    {
        await using var factory = Start(database, []);
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        return await RefreshCookie.SignInAsync(client, new TestAccount(Guid.Empty, TenantId: null, _oldEmail, SystemRoles.SuperAdmin));
    }

    private Dictionary<string, string> FleetAdminSecrets() => new()
    {
        ["FleetAdmin:Email"] = _fleetAdminEmail,
        ["FleetAdmin:InitialPassword"] = _fleetAdminPassword,
    };

    // Starts the API (the start-up steps run before the first request) and returns it for requests.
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

    private static async Task<HttpStatusCode> LoginStatusAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync(new Uri("/api/auth/login", UriKind.Relative), new { email, password });
        return response.StatusCode;
    }

    private static async Task<string> StatusAsync(string database, Guid id) =>
        (string)(await TestDatabases.QueryAsync(database, "SELECT status FROM platform_user WHERE id = @id", new NpgsqlParameter("id", id)))[0][0];

    private static Task<long> UnrevokedTokensAsync(string database, Guid id) =>
        TestDatabases.CountAsync(database, "SELECT count(*) FROM platform_refresh_token WHERE platform_user_id = @id AND revoked_at IS NULL", new NpgsqlParameter("id", id));

    private static Task<long> AuditedUpdatesAsync(string database, Guid id) =>
        TestDatabases.CountAsync(
            database,
            "SELECT count(*) FROM platform_audit_log WHERE entity_type = 'platform_user' AND entity_id = @id AND action = 'Updated' AND acted_by IS NULL",
            new NpgsqlParameter("id", id));

    private static void AssertNoLogHolds(CapturingLoggerProvider logs, params string[] values)
    {
        foreach (var entry in logs.Entries)
        {
            foreach (var value in values)
            {
                Assert.DoesNotContain(value, $"{entry.Message}\n{entry.Exception}", StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
