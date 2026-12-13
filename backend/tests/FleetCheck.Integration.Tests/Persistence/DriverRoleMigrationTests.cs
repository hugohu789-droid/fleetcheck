using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// specs/roles-and-permissions.md, 3.6, criterion 1: migration AddRoleVehicleScope gives every organisation one Driver
/// role of scope <c>assigned</c>, found missing by the link to the template, and every other role scope <c>all</c>;
/// running its statements again changes nothing; and the repair limits a Driver role the previous version wrote while
/// this one deployed. Runs on its own database: migrated to the previous migration, given rows as that version wrote
/// them, then migrated by this one.
/// </summary>
public sealed class DriverRoleMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _previousMigration = "20261212204212_AddDriversAndAssignments";
    private const string _thisMigration = "20261213044848_AddRoleVehicleScope";

    private const string _everything =
        """
        SELECT r.tenant_id || ' ' || r.id || ' ' || r.vehicle_scope || ' ' || r.updated_at || ' ' || coalesce(string_agg(p.id || ':' || p.permission_id, ',' ORDER BY p.id), '')
        FROM organisation_role r LEFT JOIN organisation_role_permission p ON p.organisation_role_id = r.id
        GROUP BY r.id ORDER BY r.id
        """;

    [Fact]
    public async Task EveryOrganisationGetsOneLimitedDriverRoleNothingElseChangesAndADeployLeftoverIsRepaired()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync(_previousMigration);
        await AddOrganisationAsync("One");
        await AddOrganisationAsync("Two");
        await ExecuteAsync(
            """
            INSERT INTO organisation_role (id, tenant_id, code, name, status, created_at, updated_at)
            SELECT gen_random_uuid(), id, 'custom_1', 'Driver', 'Active', now(), now() FROM tenant WHERE name = 'Two'
            """);
        await ExecuteAsync(
            """
            INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
            SELECT gen_random_uuid(), r.tenant_id, r.id, p.id, now(), now() FROM organisation_role r, permission p WHERE r.code = 'custom_1' AND p.code = 'vehicle:read'
            """);
        const string grants = "SELECT organisation_role_id || ' ' || permission_id FROM organisation_role_permission";
        var before = await QueryAsync(grants);

        await migrator.MigrateAsync(_thisMigration);

        const string roles = "SELECT t.name || ' ' || r.code || ' ' || r.name || ' ' || r.vehicle_scope FROM organisation_role r JOIN tenant t ON t.id = r.tenant_id WHERE r.name = 'Driver' OR r.vehicle_scope = 'Assigned' ORDER BY 1";
        Assert.Equal(["One driver Driver Assigned", "Two custom_1 Driver All", "Two driver Driver Assigned"], await QueryAsync(roles));
        Assert.Equal(["5", "6"], await QueryAsync("SELECT count(*)::text FROM organisation_role GROUP BY tenant_id ORDER BY 1"));
        Assert.Equal(
            ["dashboard:read", "todo:read", "todo:write", "vehicle:read", "vehicle_record:write"],
            await QueryAsync("SELECT DISTINCT p.code FROM organisation_role r JOIN organisation_role_permission g ON g.organisation_role_id = r.id JOIN permission p ON p.id = g.permission_id WHERE r.code = 'driver' ORDER BY 1"));

        // What the roles there were could do is as it was; only the two Driver copies' five grants each were added.
        var after = await QueryAsync(grants);
        Assert.Empty(before.Except(after));
        Assert.Equal(before.Count + 10, after.Count);

        var migrated = await QueryAsync(_everything);
        await ExecuteAsync(AddRoleVehicleScope.CopyDriverTemplate);
        await ExecuteAsync(AddRoleVehicleScope.RepairDriverScope);
        Assert.Equal(migrated, await QueryAsync(_everything));

        // The previous version, still running while this one deploys, copies every template it finds and does not name the
        // new column. The repair limits such a Driver role, once, and leaves one an Org Admin has edited since.
        await AddOrganisationAsync("During");
        await AddOrganisationAsync("Edited");
        const string scopes = "SELECT t.name || ' ' || r.vehicle_scope FROM organisation_role r JOIN tenant t ON t.id = r.tenant_id WHERE r.code = 'driver' AND t.name IN ('During', 'Edited') ORDER BY 1";
        Assert.Equal(["During All", "Edited All"], await QueryAsync(scopes));
        await ExecuteAsync("UPDATE organisation_role r SET name = 'Reaches all', updated_at = now() + interval '1 second' FROM tenant t WHERE t.id = r.tenant_id AND t.name = 'Edited' AND r.code = 'driver'");

        await ExecuteAsync(AddRoleVehicleScope.RepairDriverScope);

        Assert.Equal(["During Assigned", "Edited All"], await QueryAsync(scopes));
        Assert.Equal(["0"], await QueryAsync("SELECT count(*)::text FROM organisation_role WHERE vehicle_scope = 'Assigned' AND code <> 'driver'"));
        var repaired = await QueryAsync(_everything);
        await ExecuteAsync(AddRoleVehicleScope.RepairDriverScope);
        Assert.Equal(repaired, await QueryAsync(_everything));

        // Once the Super Admin widens the template, a copy that covers all vehicles is right, and stays.
        await ExecuteAsync("UPDATE role SET vehicle_scope = 'All' WHERE code = 'driver'");
        await AddOrganisationAsync("Later");
        await ExecuteAsync(AddRoleVehicleScope.RepairDriverScope);
        Assert.Equal(["All"], await QueryAsync("SELECT r.vehicle_scope FROM organisation_role r JOIN tenant t ON t.id = r.tenant_id WHERE r.code = 'driver' AND t.name = 'Later'"));
    }

    // As the previous version creates one: every template copied with its permissions, and no vehicle scope named.
    private async Task AddOrganisationAsync(string name)
    {
        await ExecuteAsync("INSERT INTO tenant (id, name, created_at, updated_at) VALUES (gen_random_uuid(), @name, now(), now())", ("name", name));
        await ExecuteAsync(AddOrganisationRoles.CopyTemplates);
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

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }
}
