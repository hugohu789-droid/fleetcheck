using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// FR-A4: the demo restrictions rely on is_demo, added by migration AddUserIsDemo. Users written before it,
/// and by the previous version during the deploy (it does not know the column), are ordinary accounts:
/// is_demo false. Runs on its own database: migrated to the previous migration, given users as that version
/// wrote them, then migrated to the end, then given a user as the previous version would write one.
/// </summary>
public sealed class UserIsDemoMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _previousMigration = "20261204002113_AddRefreshTokenFamilyStart";

    [Fact]
    public async Task UsersWrittenWithoutTheColumnAreNotDemoAccounts()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync(_previousMigration);

        var tenant = Guid.CreateVersion7();
        await ExecuteAsync(
            """
            INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@tenant, 'Organisation', now(), now());
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (gen_random_uuid(), @tenant, 'before@example.com', 'User', 'hash', 'Active', now(), now());
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (gen_random_uuid(), 'super-before@example.com', 'Super', 'hash', 'Active', now(), now());
            """,
            new NpgsqlParameter("tenant", tenant));

        await migrator.MigrateAsync();

        // The previous version, still running during the deploy, writes rows without the column.
        await ExecuteAsync(
            """
            INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (gen_random_uuid(), @tenant, 'during@example.com', 'User', 'hash', 'Active', now(), now());
            INSERT INTO platform_user (id, email, display_name, password_hash, status, created_at, updated_at)
            VALUES (gen_random_uuid(), 'super-during@example.com', 'Super', 'hash', 'Active', now(), now());
            """,
            new NpgsqlParameter("tenant", tenant));

        Assert.Equal([false, false], await IsDemoAsync("app_user"));
        Assert.Equal([false, false], await IsDemoAsync("platform_user"));
    }

    private async Task<List<bool>> IsDemoAsync(string table)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT is_demo FROM {table}", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var values = new List<bool>();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetBoolean(0));
        }

        return values;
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
