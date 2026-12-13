using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

/// <summary>
/// specs/roles-and-permissions.md, 3.5, criterion 1: migration AddOrganisationRoles gives every organisation its copies of
/// the templates and moves each user onto the copy of the role they held; running its copy statements again repairs what
/// the previous version wrote while this one deployed, and changes nothing else. Runs on its own database: migrated to the
/// previous migration, given rows as that version wrote them, then migrated to this one.
/// </summary>
public sealed class OrganisationRolesMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string _previousMigration = "20261212013835_AddUserProfileFields";
    private const string _migration = "20261212182404_AddOrganisationRoles"; // Not to the end: a later one adds the Driver template.

    [Fact]
    public async Task ExistingUsersKeepTheirPermissionsThroughTheirOrganisationsOwnCopies()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync(_previousMigration);
        await AddOrganisationAsync("One", "one-admin:org_admin", "one-user:org_user", "one-both:org_admin", "one-both:org_user");
        await AddOrganisationAsync("Two", "two-user:org_user");
        var before = await PermissionsAsync("role_permission rp ON rp.role_id = ur.role_id");

        await migrator.MigrateAsync(_migration);

        var after = await PermissionsAsync("organisation_role_permission rp ON rp.organisation_role_id = ur.organisation_role_id");
        foreach (var user in new[] { "one-admin", "one-both" })
        {
            Assert.Equal(before[user].Concat(["vehicle:assign", "role:read", "role:write"]).Order(StringComparer.Ordinal), after[user]);
        }

        foreach (var user in new[] { "one-user", "two-user" })
        {
            Assert.Equal(before[user].Except(["driver:read"]), after[user]);
        }

        Assert.Equal(["4", "4"], await QueryAsync("SELECT count(*)::text FROM organisation_role GROUP BY tenant_id"));
        Assert.Equal(["0"], await QueryAsync("SELECT count(*)::text FROM user_role ur JOIN organisation_role r ON r.id = ur.organisation_role_id WHERE r.tenant_id <> ur.tenant_id OR r.template_role_id <> ur.role_id"));

        // The previous version, still running while this one deploys, writes role_id only; and meanwhile an Org Admin
        // takes a permission away from a role.
        await AddOrganisationAsync("During", "during-admin:org_admin");
        await ExecuteAsync("DELETE FROM organisation_role_permission p USING organisation_role r, tenant t WHERE r.id = p.organisation_role_id AND t.id = r.tenant_id AND t.name = 'Two' AND r.code = 'org_user' AND p.permission_id = (SELECT id FROM permission WHERE code = 'cost:read')");

        await ExecuteAsync(AddOrganisationRoles.CopyTemplates);
        await ExecuteAsync(AddOrganisationRoles.CopyTemplates);

        var repaired = await PermissionsAsync("organisation_role_permission rp ON rp.organisation_role_id = ur.organisation_role_id");
        Assert.Equal(after["one-admin"], repaired["during-admin"]);
        Assert.Equal(after["one-admin"], repaired["one-admin"]);
        Assert.Equal(after["two-user"].Except(["cost:read"]), repaired["two-user"]);
        Assert.Equal(["4", "4", "4"], await QueryAsync("SELECT count(*)::text FROM organisation_role GROUP BY tenant_id"));
    }

    // Each user is "email:role"; the same email twice holds two roles.
    private async Task AddOrganisationAsync(string name, params string[] users)
    {
        var tenant = Guid.CreateVersion7();
        await ExecuteAsync("INSERT INTO tenant (id, name, created_at, updated_at) VALUES (@tenant, @name, now(), now())", ("tenant", tenant), ("name", name));
        foreach (var user in users.Select(u => u.Split(':')).GroupBy(u => u[0], u => u[1]))
        {
            var id = Guid.CreateVersion7();
            await ExecuteAsync(
                "INSERT INTO app_user (id, tenant_id, email, display_name, password_hash, status, created_at, updated_at) VALUES (@id, @tenant, @email, 'User', 'hash', 'Active', now(), now())",
                ("id", id), ("tenant", tenant), ("email", user.Key));
            foreach (var role in user)
            {
                await ExecuteAsync(
                    "INSERT INTO user_role (id, tenant_id, app_user_id, role_id, created_at, updated_at) SELECT gen_random_uuid(), @tenant, @id, r.id, now(), now() FROM role r WHERE r.code = @role",
                    ("tenant", tenant), ("id", id), ("role", role));
            }
        }
    }

    private async Task<Dictionary<string, List<string>>> PermissionsAsync(string join) =>
        (await QueryAsync($"SELECT DISTINCT u.email || ' ' || p.code FROM app_user u JOIN user_role ur ON ur.app_user_id = u.id JOIN {join} JOIN permission p ON p.id = rp.permission_id"))
            .Select(row => row.Split(' '))
            .GroupBy(row => row[0], row => row[1])
            .ToDictionary(g => g.Key, g => g.Order(StringComparer.Ordinal).ToList());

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
