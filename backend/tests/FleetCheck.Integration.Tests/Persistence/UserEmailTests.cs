using FleetCheck.Application.Common;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// FR-A1: login is by email alone, so an email is unique across all organisations, and among platform
/// users, whatever its case. The database enforces it with unique indexes on lower(email)
/// (docs/database.md, exceptions). The rows written with SQL skip Domain's lower-casing, to show that
/// the index itself ignores case. A duplicate between app_user and platform_user is checked by the code
/// that creates users, not here.
/// </summary>
public sealed class UserEmailTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private const string _hash = "AQAAAAIAAYagAAAAEExampleHashOnly";
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private Guid _tenantA;
    private Guid _tenantB;

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        await db.Database.MigrateAsync();
        var a = new Tenant("Organisation A");
        var b = new Tenant("Organisation B");
        db.Tenants.AddRange(a, b);
        await db.SaveChangesAsync();
        (_tenantA, _tenantB) = (a.Id, b.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task AnEmailUsedInOneOrganisationIsRefusedInAnother()
    {
        var email = UniqueEmail();
        await AddAppUserAsync(_tenantA, email);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAppUserAsync(_tenantB, email));
    }

    [Fact]
    public async Task AnOrganisationUsersEmailIsUniqueWhateverItsCaseInTheDatabase()
    {
        var email = UniqueEmail();
        await InsertAppUserAsync(_tenantA, email);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertAppUserAsync(_tenantB, email.ToUpperInvariant()));
        Assert.Equal("ux_app_user_lower_email", error.ConstraintName);
    }

    [Fact]
    public async Task APlatformUsersEmailIsUniqueWhateverItsCaseInTheDatabase()
    {
        var email = UniqueEmail();
        await InsertPlatformUserAsync(email);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertPlatformUserAsync(email.ToUpperInvariant()));
        Assert.Equal("ux_platform_user_lower_email", error.ConstraintName);
    }

    // A fresh address per test, because the tests share one database.
    private static string UniqueEmail() => $"same-{Guid.CreateVersion7()}@example.com";

    private async Task AddAppUserAsync(Guid tenantId, string email)
    {
        using var _ = TenantScope.For(tenantId);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        db.Add(new AppUser(email, "Test user", _hash));
        await db.SaveChangesAsync();
    }

    private Task InsertAppUserAsync(Guid tenantId, string email) =>
        ExecuteAsync(
            """
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@id, @tenant, @email, 'Test user', @hash, 'Active', now(), now())
            """,
            new NpgsqlParameter("id", Guid.CreateVersion7()),
            new NpgsqlParameter("tenant", tenantId),
            new NpgsqlParameter("email", email),
            new NpgsqlParameter("hash", _hash));

    private Task InsertPlatformUserAsync(string email) =>
        ExecuteAsync(
            """
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@id, @email, 'Test user', @hash, 'Active', now(), now())
            """,
            new NpgsqlParameter("id", Guid.CreateVersion7()),
            new NpgsqlParameter("email", email),
            new NpgsqlParameter("hash", _hash));

    private async Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }
}
