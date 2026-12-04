using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// Absolute session lifetime (SPEC FR-A2): migration AddRefreshTokenFamilyStart fills family_started_at on
/// tokens issued before it, with the time their family's first token was created, and caps their expiry at
/// the session end, as this version issues them. Runs on its own database:
/// migrated to the previous migration, given rows as that version wrote them, then migrated to the end.
/// </summary>
public sealed class RefreshTokenFamilyStartMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _previousMigration = "20261203220637_AddRefreshTokens";
    private static readonly DateTimeOffset _day0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task TokensIssuedBeforeTheMigrationGetTheirFamilysFirstCreationTime()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(_previousMigration);

        var tenant = Guid.CreateVersion7();
        var appUser = Guid.CreateVersion7();
        var platformUser = Guid.CreateVersion7();
        var (orgFamily, otherOrgFamily, platformFamily, oldFamily) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await ExecuteAsync(
            """
            INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@tenant, 'Organisation A', now(), now());
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@app_user, @tenant, 'migration-a@example.com', 'User', 'hash', 'Active', now(), now());
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (@platform_user, 'migration-super@example.com', 'Super', 'hash', 'Active', now(), now());
            """,
            new("tenant", tenant), new("app_user", appUser), new("platform_user", platformUser));

        // A family signed in on day 0 and rotated on days 3 and 6, listed out of order; a second family from
        // day 5; a platform family from day 2, rotated on day 4.
        await InsertTokenAsync("refresh_token", tenant, appUser, orgFamily, createdOnDay: 6);
        await InsertTokenAsync("refresh_token", tenant, appUser, orgFamily, createdOnDay: 0);
        await InsertTokenAsync("refresh_token", tenant, appUser, orgFamily, createdOnDay: 3);
        await InsertTokenAsync("refresh_token", tenant, appUser, otherOrgFamily, createdOnDay: 5);
        await InsertTokenAsync("platform_refresh_token", tenant: null, platformUser, platformFamily, createdOnDay: 4);
        await InsertTokenAsync("platform_refresh_token", tenant: null, platformUser, platformFamily, createdOnDay: 2);


        // A family from day 0 rotated on day 28: that version gave the token 7 days, to day 35.
        await InsertTokenAsync("platform_refresh_token", tenant: null, platformUser, oldFamily, createdOnDay: 0);
        await InsertTokenAsync("platform_refresh_token", tenant: null, platformUser, oldFamily, createdOnDay: 28);

        await migrator.MigrateAsync();

        Assert.Equal([_day0, _day0, _day0], await FamilyStartsAsync("refresh_token", orgFamily));
        Assert.Equal([_day0.AddDays(5)], await FamilyStartsAsync("refresh_token", otherOrgFamily));
        Assert.Equal([_day0.AddDays(2), _day0.AddDays(2)], await FamilyStartsAsync("platform_refresh_token", platformFamily));

        // Expiries are capped at the session end (day 30 for the old family); shorter ones are unchanged.
        Assert.Equal([_day0.AddDays(7), _day0.AddDays(30)], await ExpiriesAsync("platform_refresh_token", oldFamily));
        Assert.Equal([_day0.AddDays(7), _day0.AddDays(10), _day0.AddDays(13)], await ExpiriesAsync("refresh_token", orgFamily));
    }

    private async Task<List<DateTimeOffset>> ExpiriesAsync(string table, Guid family)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT expires_at FROM {table} WHERE family_id = @family ORDER BY expires_at", connection);
        command.Parameters.AddWithValue("family", family);
        await using var reader = await command.ExecuteReaderAsync();
        var expiries = new List<DateTimeOffset>();
        while (await reader.ReadAsync())
        {
            expiries.Add(reader.GetFieldValue<DateTimeOffset>(0));
        }

        return expiries;
    }

    private Task InsertTokenAsync(string table, Guid? tenant, Guid user, Guid family, int createdOnDay)
    {
        var createdAt = _day0.AddDays(createdOnDay);
        var (columns, values) = tenant is null
            ? ("platform_user_id", "@user")
            : ("tenant_id, app_user_id", "@tenant, @user");
        return ExecuteAsync(
            $"""
            INSERT INTO {table} (id, {columns}, family_id, token_hash, expires_at, created_at, updated_at)
            VALUES (@id, {values}, @family, @hash, @expires_at, @created_at, @created_at)
            """,
            new("id", Guid.CreateVersion7()),
            new("tenant", (object?)tenant ?? DBNull.Value),
            new("user", user),
            new("family", family),
            new("hash", Guid.CreateVersion7().ToString("N")),
            new("expires_at", createdAt.AddDays(7)),
            new("created_at", createdAt));
    }

    private async Task<List<DateTimeOffset>> FamilyStartsAsync(string table, Guid family)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT family_started_at FROM {table} WHERE family_id = @family", connection);
        command.Parameters.AddWithValue("family", family);
        await using var reader = await command.ExecuteReaderAsync();
        var starts = new List<DateTimeOffset>();
        while (await reader.ReadAsync())
        {
            starts.Add(reader.GetFieldValue<DateTimeOffset>(0));
        }

        return starts;
    }

    private async Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }
}
