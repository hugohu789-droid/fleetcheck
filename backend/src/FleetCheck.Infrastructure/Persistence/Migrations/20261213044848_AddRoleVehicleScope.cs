using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1814, CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddRoleVehicleScope : Migration
{
    /// <summary>
    /// Gives each organisation its copy of the Driver template, with its scope and permissions. An organisation is skipped
    /// only when it has a role copied from the template, found by that link and never by a code or a name. Safe to run
    /// again: only what is missing is added, and a copy that has permissions is left alone
    /// (specs/roles-and-permissions.md, 3.4 and 3.6). The keys are UUID v4, as in AddOrganisationRoles.
    /// </summary>
    public const string CopyDriverTemplate =
        """
        INSERT INTO organisation_role (id, tenant_id, code, name, template_role_id, status, vehicle_scope, created_at, updated_at)
        SELECT gen_random_uuid(), t.id, r.code, r.name, r.id, 'Active', r.vehicle_scope, now(), now()
        FROM tenant t CROSS JOIN role r
        WHERE r.code = 'driver' AND r.scope = 'Organisation'
          AND NOT EXISTS (SELECT 1 FROM organisation_role o WHERE o.tenant_id = t.id AND o.template_role_id = r.id);

        INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
        SELECT gen_random_uuid(), o.tenant_id, o.id, rp.permission_id, now(), now()
        FROM organisation_role o
        JOIN role r ON r.id = o.template_role_id AND r.code = 'driver'
        JOIN role_permission rp ON rp.role_id = r.id
        WHERE NOT EXISTS (SELECT 1 FROM organisation_role_permission p WHERE p.tenant_id = o.tenant_id AND p.organisation_role_id = o.id);
        """;

    /// <summary>
    /// Not run by the migration. An organisation created by the previous version while this one deploys gets a Driver role
    /// that reaches every vehicle, since that version does not know the scope; this repairs it. A later run of
    /// <c>AddOrganisationRoles.CopyTemplates</c> can create such a role too, for the same reason: run this after it. Safe to run
    /// again; it leaves a role an Org Admin has changed since (its <c>updated_at</c> moved), and does nothing once the
    /// template itself covers all vehicles.
    /// </summary>
    public const string RepairDriverScope =
        """
        UPDATE organisation_role o SET vehicle_scope = 'Assigned', updated_at = now()
        FROM role r
        WHERE r.id = o.template_role_id AND r.code = 'driver' AND r.vehicle_scope = 'Assigned' AND o.vehicle_scope = 'All' AND o.updated_at = o.created_at;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "vehicle_scope",
            table: "role",
            type: "text",
            nullable: false,
            defaultValue: "All");

        migrationBuilder.AddColumn<string>(
            name: "vehicle_scope",
            table: "organisation_role",
            type: "text",
            nullable: false,
            defaultValue: "All");

        migrationBuilder.InsertData(
            table: "role",
            columns: new[] { "id", "code", "created_at", "created_by", "is_system", "name", "scope", "updated_at", "updated_by", "vehicle_scope" },
            values: new object[] { new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), "driver", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, "Driver", "Organisation", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Assigned" });

        migrationBuilder.InsertData(
            table: "role_permission",
            columns: new[] { "id", "created_at", "created_by", "permission_id", "role_id", "updated_at", "updated_by" },
            values: new object[,]
            {
                { new Guid("01a26dba-56f1-7012-9f7d-2ec4855c8608"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-70f7-86e2-2f62b60027fa"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26dba-56f1-708b-ad23-1772da48b2bd"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e22-be6f-0360017c09c5"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26dba-56f1-750d-9a1e-93f2dfec6ed4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7521-b09b-0b1c47b002ae"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26dba-56f1-7ddf-b79f-17d723886822"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-75c2-aef0-0ad8094f1cf1"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26dba-56f1-7e35-8f61-a2bcd0bb3f20"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7ba5-b637-1bcfbe0673b7"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_role_vehicle_scope",
            table: "role",
            sql: "vehicle_scope IN ('All', 'Assigned')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_organisation_role_vehicle_scope",
            table: "organisation_role",
            sql: "vehicle_scope IN ('All', 'Assigned')");

        migrationBuilder.Sql(CopyDriverTemplate);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // A Driver copy would otherwise lose its limit and reach every vehicle. The deletes fail, and nothing is undone, while
        // a user still holds one: give them another role first.
        migrationBuilder.Sql(
            """
            DELETE FROM organisation_role_permission p USING organisation_role o, role r
            WHERE o.id = p.organisation_role_id AND o.tenant_id = p.tenant_id AND r.id = o.template_role_id AND r.code = 'driver';
            DELETE FROM organisation_role o USING role r WHERE r.id = o.template_role_id AND r.code = 'driver';
            """);

        migrationBuilder.DropCheckConstraint(
            name: "ck_role_vehicle_scope",
            table: "role");

        migrationBuilder.DropCheckConstraint(
            name: "ck_organisation_role_vehicle_scope",
            table: "organisation_role");

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26dba-56f1-7012-9f7d-2ec4855c8608"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26dba-56f1-708b-ad23-1772da48b2bd"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26dba-56f1-750d-9a1e-93f2dfec6ed4"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26dba-56f1-7ddf-b79f-17d723886822"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26dba-56f1-7e35-8f61-a2bcd0bb3f20"));

        migrationBuilder.DeleteData(
            table: "role",
            keyColumn: "id",
            keyValue: new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"));

        migrationBuilder.DropColumn(
            name: "vehicle_scope",
            table: "role");

        migrationBuilder.DropColumn(
            name: "vehicle_scope",
            table: "organisation_role");
    }
}
