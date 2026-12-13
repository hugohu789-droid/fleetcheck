using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// SPEC 3.1 to 3.4: the platform role and the role templates with their first permissions, seeded by migration. The
/// expected grants are written here from the SPEC 3.3 menu table and the 3.4 templates, so a change to the seed must also
/// change this test.
/// </summary>
public class RbacSeedTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    // SPEC 3.3, per menu row: what each role may do. "My ..." and "assigned vehicles only" limits for
    // the Org User are applied by the features themselves (FR-U3), not by separate codes.
    private static readonly Dictionary<string, string[]> _expectedGrants = new()
    {
        ["super_admin"] =
        [
            "dashboard:read", // Dashboard: platform dashboard
            "todo:read", "todo:write", // To-do: platform to-dos
            "tenant:manage", // Organisations and subscriptions
            "telematics_provider:manage", // Telematics: providers and integration settings
            "platform_log:read", // System logs: all logs
            "class_default:manage", // Vehicle classes: system defaults
            "rule:read", "rule:write", // Compliance rules: rule packs (read/write)
            "announcement:read", "announcement:manage", // Announcements: manage
            "report:generate", // Reports
            "platform_user:manage", // Users and roles: platform users
            "role_template:manage", // Roles: the templates
            "system_setting:manage", // System settings: data dictionary, system parameters
        ],
        ["org_admin"] =
        [
            "dashboard:read", // Dashboard: organisation dashboard
            "todo:read", "todo:write", // To-do: all organisation to-dos
            "vehicle:read", "vehicle:write", "vehicle_record:write", "vehicle:assign", "vehicle:return", // Vehicles: all, edit vehicle facts and records, assign drivers, return their own
            "driver:read", "driver:write", // Drivers: read/write
            "maintenance:read", "maintenance:write", "cost:read", "cost:write", "usage:read", "usage:write", // all vehicles, read/write
            "device:manage", // Telematics devices: organisation devices, link to vehicles
            "log:read", // System logs: own organisation's logs
            "class:read", "class:customise", // Vehicle classes: organisation classes (customise)
            "rule:read", // Compliance rules: read
            "announcement:read", // Announcements: read
            "report:generate", // Reports
            "user:read", "user:write", "role:read", "role:write", // Users and roles: the organisation's
            "tenant_setting:manage", // System settings: organisation settings
        ],
        ["fleet_manager"] = // 3.4: no users or roles, no settings
        [
            "dashboard:read", "todo:read", "todo:write",
            "vehicle:read", "vehicle:write", "vehicle_record:write", "vehicle:assign", "driver:read", "driver:write",
            "maintenance:read", "maintenance:write", "cost:read", "cost:write", "usage:read", "usage:write",
            "class:read", "rule:read", "announcement:read", "report:generate",
        ],
        ["compliance_auditor"] = // 3.4: every view permission, the logs and reports; nothing that writes
        [
            "dashboard:read", "todo:read", "vehicle:read", "driver:read", "maintenance:read", "cost:read", "usage:read",
            "class:read", "rule:read", "announcement:read", "user:read", "role:read", "log:read", "report:generate",
        ],
        ["org_user"] =
        [
            "dashboard:read", // Dashboard
            "todo:read", "todo:write", // To-do
            "vehicle:read", "vehicle_record:write", "vehicle:return", // Vehicles: assigned: add records only; others: read
            "maintenance:read", "maintenance:write", "cost:read", "cost:write", "usage:read", "usage:write", // assigned vehicles: add and edit own entries
            "class:read", // Vehicle classes: read
            "rule:read", // Compliance rules: read
            "announcement:read", // Announcements: read
            "report:generate", // Reports
        ],
        ["driver"] = // 3.6: their own vehicles, and their own log entries
        [
            "dashboard:read", "todo:read", "todo:write", "vehicle:read", "vehicle_record:write", "vehicle:return",
            "maintenance:read", "maintenance:write", "cost:read", "cost:write",
        ],
    };

    [Fact]
    public async Task ThePlatformRoleAndTheTemplatesAreSeededWithTheirScopes()
    {
        var roles = await QueryAsync("SELECT code || ' ' || scope || ' ' || vehicle_scope || ' ' || is_system FROM role ORDER BY code");

        Assert.Equal(
            [
                "compliance_auditor Organisation All true", "driver Organisation Assigned true", "fleet_manager Organisation All true",
                "org_admin Organisation All true", "org_user Organisation All true", "super_admin Platform All true",
            ],
            roles);
    }

    [Fact]
    public async Task EachRoleHasExactlyThePermissionsFromSpec33()
    {
        foreach (var (role, expected) in _expectedGrants)
        {
            var granted = await QueryAsync(
                "SELECT p.code FROM role_permission rp JOIN role r ON r.id = rp.role_id JOIN permission p ON p.id = rp.permission_id "
                + $"WHERE r.code = '{role}' ORDER BY p.code");

            Assert.Equal(expected.Order(StringComparer.Ordinal), granted);
        }
    }

    [Fact]
    public async Task EveryPermissionIsGrantedToSomeRoleAndHasADescription()
    {
        var all = await QueryAsync("SELECT code FROM permission WHERE description <> '' ORDER BY code");

        Assert.Equal(_expectedGrants.Values.SelectMany(g => g).Distinct().Order(StringComparer.Ordinal), all);
    }

    private async Task<List<string>> QueryAsync(string sql)
    {
        await using (var factory = new ApiFactory(postgres.ConnectionString))
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().Database.MigrateAsync();
        }

        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        var rows = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }
}
