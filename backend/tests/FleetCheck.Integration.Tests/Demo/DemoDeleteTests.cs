using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Demo;

/// <summary>
/// FR-A4: demo accounts cannot delete organisations or users, a demo platform user included. Checked on
/// every save that deletes one (DemoDeleteInterceptor), so the delete features built later need not call
/// the rule. Accounts that are not demo accounts, and code with nobody signed in, are not affected.
/// </summary>
public sealed class DemoDeleteTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private readonly SignedInAs _signedIn = new();
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private string _database = null!;
    private Guid _organisationA;
    private Guid _organisationB;

    public async Task InitializeAsync()
    {
        // A database of its own, migrated and seeded with the demo data, because the demo emails are fixed.
        var builder = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = $"demo_delete_{Guid.NewGuid():N}" };
        await using (var connection = new NpgsqlConnection(postgres.ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {builder.Database}", connection);
            await create.ExecuteNonQueryAsync();
        }

        _database = builder.ConnectionString;
        await using (var migrate = new ApiFactory(_database))
        {
            await using var scope = migrate.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        }

        _factory = new ApiFactory(_database, services => services.AddSingleton<ICurrentUser>(_signedIn), demoEnabled: true);
        _ = _factory.Services;
        _organisationA = await ScalarAsync<Guid>("SELECT id FROM tenant WHERE name = @name", new NpgsqlParameter("name", DemoAccounts.OrganisationA));
        _organisationB = await ScalarAsync<Guid>("SELECT id FROM tenant WHERE name = @name", new NpgsqlParameter("name", DemoAccounts.OrganisationB));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task ADemoOrgAdminCannotDeleteAUserOfTheirOrganisation()
    {
        _signedIn.UserId = await UserIdAsync("app_user", "orgadmin.a@demo.fleetcheck.test");
        var target = await AddUserAsync(_organisationA, isDemo: false);

        var refused = await Assert.ThrowsAsync<DemoAccountRestrictedException>(() => DeleteUserAsync(_organisationA, target));

        Assert.Equal("A demo account cannot delete organisations or users.", refused.Message);
        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM app_user WHERE id = @id", new NpgsqlParameter("id", target)));
    }

    [Fact]
    public async Task TheDemoSuperAdminCannotDeleteAnOrganisation()
    {
        _signedIn.UserId = await AddDemoPlatformUserAsync();
        var empty = await AddOrganisationAsync();

        await Assert.ThrowsAsync<DemoAccountRestrictedException>(async () =>
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            db.Tenants.Remove(await db.Tenants.SingleAsync(t => t.Id == empty));
            await db.SaveChangesAsync();
        });

        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM tenant WHERE id = @id", new NpgsqlParameter("id", empty)));
    }

    [Fact]
    public async Task TheDemoSuperAdminCannotDeleteAUserFromInsideAnOrganisationsScope()
    {
        // As PlatformQuery does: the Super Admin works in an organisation's scope but is still a platform user.
        _signedIn.UserId = await AddDemoPlatformUserAsync();
        var target = await AddUserAsync(_organisationB, isDemo: false);

        await Assert.ThrowsAsync<DemoAccountRestrictedException>(() => DeleteUserAsync(_organisationB, target));

        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM app_user WHERE id = @id", new NpgsqlParameter("id", target)));
    }

    [Fact]
    public async Task TheDemoSuperAdminCannotDeleteAPlatformUser()
    {
        _signedIn.UserId = await AddDemoPlatformUserAsync();
        var target = Guid.CreateVersion7();
        await ExecuteAsync(
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@id, @email, 'Platform user', 'hash', 'Active', now(), now())
            """,
            new NpgsqlParameter("id", target), new NpgsqlParameter("email", $"{target:N}@example.com"));

        await Assert.ThrowsAsync<DemoAccountRestrictedException>(async () =>
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            db.Remove(await db.Set<PlatformUser>().SingleAsync(u => u.Id == target));
            await db.SaveChangesAsync();
        });

        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM platform_user WHERE id = @id", new NpgsqlParameter("id", target)));
    }

    [Fact]
    public async Task ADemoOrgUserCannotDeleteAUserEither()
    {
        _signedIn.UserId = await UserIdAsync("app_user", "orguser.b@demo.fleetcheck.test");
        var target = await AddUserAsync(_organisationB, isDemo: false);

        await Assert.ThrowsAsync<DemoAccountRestrictedException>(() => DeleteUserAsync(_organisationB, target));

        Assert.Equal(1L, await ScalarAsync<long>("SELECT count(*) FROM app_user WHERE id = @id", new NpgsqlParameter("id", target)));
    }

    [Fact]
    public async Task TheRuleHoldsForTheSynchronousSaveToo()
    {
        _signedIn.UserId = await UserIdAsync("app_user", "orgadmin.a@demo.fleetcheck.test");
        var target = await AddUserAsync(_organisationA, isDemo: false);

        Assert.Throws<DemoAccountRestrictedException>(() =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            using var _ = TenantScope.For(_organisationA);
            db.Remove(db.Set<AppUser>().Single(u => u.Id == target));
            db.SaveChanges();
        });
    }

    [Fact]
    public async Task AnAccountThatIsNotADemoAccountCanDelete()
    {
        _signedIn.UserId = await AddUserAsync(_organisationA, isDemo: false);
        var target = await AddUserAsync(_organisationA, isDemo: false);

        await DeleteUserAsync(_organisationA, target);

        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM app_user WHERE id = @id", new NpgsqlParameter("id", target)));
    }

    [Fact]
    public async Task WithNobodySignedInADeleteIsNotChecked()
    {
        _signedIn.UserId = null;
        var target = await AddUserAsync(_organisationA, isDemo: false);

        await DeleteUserAsync(_organisationA, target);

        Assert.Equal(0L, await ScalarAsync<long>("SELECT count(*) FROM app_user WHERE id = @id", new NpgsqlParameter("id", target)));
    }

    private async Task DeleteUserAsync(Guid organisation, Guid userId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        using var _ = TenantScope.For(organisation);
        db.Remove(await db.Set<AppUser>().SingleAsync(u => u.Id == userId));
        await db.SaveChangesAsync();
    }

    // Written with SQL, so the setup does not go through the check under test.
    private async Task<Guid> AddUserAsync(Guid organisation, bool isDemo)
    {
        var id = Guid.CreateVersion7();
        await ExecuteAsync(
            """
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, is_demo, created_at, updated_at)
            VALUES (@id, @tenant, @email, 'User', 'hash', 'Active', @is_demo, now(), now())
            """,
            new NpgsqlParameter("id", id), new NpgsqlParameter("tenant", organisation), new NpgsqlParameter("email", $"{id:N}@example.com"), new NpgsqlParameter("is_demo", isDemo));
        return id;
    }

    private async Task<Guid> AddOrganisationAsync()
    {
        var id = Guid.CreateVersion7();
        await ExecuteAsync("INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@id, 'Empty organisation', now(), now())", new NpgsqlParameter("id", id));
        return id;
    }

    // A demo platform user, as earlier versions seeded the public Super Admin: DemoDeleteInterceptor still guards
    // is_demo platform users (FR-A4), though the seed no longer writes one. Written with SQL, as above.
    private async Task<Guid> AddDemoPlatformUserAsync()
    {
        var id = Guid.CreateVersion7();
        await ExecuteAsync(
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, is_demo, created_at, updated_at)
            VALUES (@id, @email, 'Demo Super Admin', 'hash', 'Active', true, now(), now())
            """,
            new NpgsqlParameter("id", id), new NpgsqlParameter("email", $"demo-super-{id:N}@example.com"));
        return id;
    }

    private Task<Guid> UserIdAsync(string table, string email) =>
        ScalarAsync<Guid>($"SELECT id FROM {table} WHERE email = @email", new NpgsqlParameter("email", email));

    private async Task<T> ScalarAsync<T>(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(_database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        return (T)(await command.ExecuteScalarAsync())!; // Every query here returns one row.
    }

    private async Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(_database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class SignedInAs : ICurrentUser
    {
        public Guid? UserId { get; set; }

        public Domain.Logs.ActorKind? Kind => UserId is null ? null : Domain.Logs.ActorKind.AppUser;

        public bool Holds(string permission) => false;
    }
}
