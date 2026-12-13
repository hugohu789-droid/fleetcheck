using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// specs/maintenance-and-usage.md, "Vehicle log", task 1, criterion 3: migration AddVehicleReturnAndInspectionResult gives
/// <c>vehicle:return</c> to an existing organisation's copies of three templates, and to nothing else. Runs on its own
/// database: migrated to the previous migration, given rows as that version wrote them, then migrated by this one.
/// </summary>
public sealed class VehicleReturnMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _previousMigration = "20261213044848_AddRoleVehicleScope";
    private const string _thisMigration = "20261213085740_AddVehicleReturnAndInspectionResult";

    private const string _holders =
        """
        SELECT t.name || ' ' || r.name FROM organisation_role r JOIN tenant t ON t.id = r.tenant_id
        JOIN organisation_role_permission g ON g.organisation_role_id = r.id JOIN permission p ON p.id = g.permission_id
        WHERE p.code = 'vehicle:return' ORDER BY 1
        """;

    [Fact]
    public async Task TheCopiesOfThreeTemplatesGetItOnceAndNoOtherRoleDoes()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync(_previousMigration);
        await ExecuteAsync("INSERT INTO tenant (id, name, created_at, updated_at) VALUES (gen_random_uuid(), 'One', now(), now()), (gen_random_uuid(), 'Two', now(), now())");
        await ExecuteAsync(AddOrganisationRoles.CopyTemplates);

        // In Two: the Driver copy renamed, a role of its own called Driver, and an Organisation User who sees no vehicles.
        await ExecuteAsync(
            """
            UPDATE organisation_role r SET name = 'Courier' FROM tenant t WHERE t.id = r.tenant_id AND t.name = 'Two' AND r.code = 'driver';
            INSERT INTO organisation_role (id, tenant_id, code, name, status, vehicle_scope, created_at, updated_at)
            SELECT gen_random_uuid(), id, 'custom_1', 'Driver', 'Active', 'All', now(), now() FROM tenant WHERE name = 'Two';
            INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
            SELECT gen_random_uuid(), r.tenant_id, r.id, p.id, now(), now() FROM organisation_role r, permission p WHERE r.code = 'custom_1' AND p.code = 'vehicle:read';
            DELETE FROM organisation_role_permission g USING organisation_role r, tenant t, permission p
            WHERE r.id = g.organisation_role_id AND t.id = r.tenant_id AND p.id = g.permission_id
              AND t.name = 'Two' AND r.code = 'org_user' AND p.code LIKE 'vehicle%';
            """);

        // The Super Admin took vehicles away from the Organisation User template too.
        await ExecuteAsync(
            """
            DELETE FROM role_permission g USING role r, permission p
            WHERE r.id = g.role_id AND p.id = g.permission_id AND r.code = 'org_user' AND p.code LIKE 'vehicle%'
            """);
        const string grants = "SELECT id::text FROM organisation_role_permission";
        var before = await QueryAsync(grants);

        await migrator.MigrateAsync(_thisMigration);

        string[] expected = ["One Driver", "One Organisation Admin", "One Organisation User", "Two Courier", "Two Organisation Admin"];
        Assert.Equal(expected, await QueryAsync(_holders));
        var after = await QueryAsync(grants);
        Assert.Empty(before.Except(after));
        Assert.Equal(before.Count + 5, after.Count);
        Assert.Equal(
            ["driver", "org_admin"],
            await QueryAsync("SELECT r.code FROM role r JOIN role_permission g ON g.role_id = r.id JOIN permission p ON p.id = g.permission_id WHERE p.code = 'vehicle:return' ORDER BY 1"));

        await ExecuteAsync(AddVehicleReturnAndInspectionResult.GiveReturn);
        Assert.Equal(after.Order(), (await QueryAsync(grants)).Order());

        await migrator.MigrateAsync(_previousMigration);
        Assert.Equal(before.Order(), (await QueryAsync(grants)).Order());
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
