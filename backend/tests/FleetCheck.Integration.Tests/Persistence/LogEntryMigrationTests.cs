using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 2: migration AddLogEntries gives the four permissions to an existing
/// organisation's copy of the Driver template, and to nothing else. Runs on its own database, as
/// <see cref="VehicleReturnMigrationTests"/>.
/// </summary>
public sealed class LogEntryMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _previousMigration = "20261213085740_AddVehicleReturnAndInspectionResult";
    private const string _thisMigration = "20261213114355_AddLogEntries";

    [Fact]
    public async Task OnlyTheCopiesOfTheDriverTemplateGetThemAndOnce()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync(_previousMigration);
        await ExecuteAsync(
            "INSERT INTO tenant (id, name, created_at, updated_at) VALUES (gen_random_uuid(), 'One', now(), now()), (gen_random_uuid(), 'Two', now(), now()), (gen_random_uuid(), 'Three', now(), now())");
        await ExecuteAsync(AddOrganisationRoles.CopyTemplates);

        // Two renamed its copy and gave it cost:read already; Three's copy sees no vehicles; Two has its own role called
        // Driver; and the Super Admin gave the template cost:read.
        await ExecuteAsync(
            """
            UPDATE organisation_role r SET name = 'Courier' FROM tenant t WHERE t.id = r.tenant_id AND t.name = 'Two' AND r.code = 'driver';
            INSERT INTO organisation_role (id, tenant_id, code, name, status, vehicle_scope, created_at, updated_at)
            SELECT gen_random_uuid(), id, 'custom_1', 'Driver', 'Active', 'All', now(), now() FROM tenant WHERE name = 'Two';
            INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
            SELECT gen_random_uuid(), r.tenant_id, r.id, p.id, now(), now() FROM organisation_role r JOIN tenant t ON t.id = r.tenant_id, permission p
            WHERE t.name = 'Two' AND ((r.code = 'custom_1' AND p.code = 'vehicle:read') OR (r.code = 'driver' AND p.code = 'cost:read'));
            DELETE FROM organisation_role_permission g USING organisation_role r, tenant t, permission p
            WHERE r.id = g.organisation_role_id AND t.id = r.tenant_id AND p.id = g.permission_id
              AND t.name = 'Three' AND r.code = 'driver' AND p.code LIKE 'vehicle%';
            INSERT INTO role_permission (id, role_id, permission_id, created_at, updated_at)
            SELECT gen_random_uuid(), r.id, p.id, now(), now() FROM role r, permission p WHERE r.code = 'driver' AND p.code = 'cost:read';
            """);
        const string grants = "SELECT id::text FROM organisation_role_permission";
        var before = await QueryAsync(grants);

        await migrator.MigrateAsync(_thisMigration);

        var after = await QueryAsync(grants);
        Assert.Empty(before.Except(after));
        Assert.Equal(before.Count + 4 + 3, after.Count);
        Assert.Equal(
            ["One Driver 4", "Two Courier 4"],
            await QueryAsync(
                """
                SELECT t.name || ' ' || r.name || ' ' || count(*) FROM organisation_role r JOIN tenant t ON t.id = r.tenant_id
                JOIN organisation_role_permission g ON g.organisation_role_id = r.id JOIN permission p ON p.id = g.permission_id
                WHERE (r.code = 'driver' OR r.name = 'Driver') AND (p.code LIKE 'cost:%' OR p.code LIKE 'maintenance:%')
                GROUP BY t.name, r.name ORDER BY 1
                """));
        Assert.Equal(
            ["cost:read", "cost:write", "maintenance:read", "maintenance:write"],
            await QueryAsync(
                """
                SELECT p.code FROM role r JOIN role_permission g ON g.role_id = r.id JOIN permission p ON p.id = g.permission_id
                WHERE r.code = 'driver' AND (p.code LIKE 'cost:%' OR p.code LIKE 'maintenance:%') ORDER BY 1
                """));

        await ExecuteAsync(AddLogEntries.GiveDriversTheLog);
        Assert.Equal(after.Order(), (await QueryAsync(grants)).Order());

        // Back: the table goes, the organisations' roles stay as they are.
        await migrator.MigrateAsync(_previousMigration);
        Assert.Equal(after.Order(), (await QueryAsync(grants)).Order());
    }

    private async Task<List<string>> QueryAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
