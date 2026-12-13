using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1814, CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddVehicleReturnAndInspectionResult : Migration
{
    /// <summary>
    /// Gives <c>vehicle:return</c> to each organisation's copy of the Organisation Admin, Organisation User and Driver
    /// templates, found by its link to the template, never by a code or a name
    /// (specs/maintenance-and-usage.md, "Vehicle log", task 1). A role or template an admin has taken
    /// <c>vehicle:read</c> away from is left without it, since it needs that one. Safe to run again. The keys are UUID
    /// v4, as in AddOrganisationRoles.
    /// </summary>
    public const string GiveReturn =
        """
        DELETE FROM role_permission g USING permission p
        WHERE p.id = g.permission_id AND p.code = 'vehicle:return'
          AND NOT EXISTS (SELECT 1 FROM role_permission v JOIN permission vp ON vp.id = v.permission_id WHERE v.role_id = g.role_id AND vp.code = 'vehicle:read');

        INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
        SELECT gen_random_uuid(), o.tenant_id, o.id, p.id, now(), now()
        FROM organisation_role o
        JOIN role r ON r.id = o.template_role_id AND r.code IN ('org_admin', 'org_user', 'driver')
        JOIN permission p ON p.code = 'vehicle:return'
        WHERE EXISTS (SELECT 1 FROM organisation_role_permission v JOIN permission vp ON vp.id = v.permission_id WHERE v.tenant_id = o.tenant_id AND v.organisation_role_id = o.id AND vp.code = 'vehicle:read')
          AND NOT EXISTS (SELECT 1 FROM organisation_role_permission g WHERE g.tenant_id = o.tenant_id AND g.organisation_role_id = o.id AND g.permission_id = p.id);
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_todo_tenant_id_vehicle_id_obligation_code_open",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_compliance_record_limit",
            table: "compliance_record");

        migrationBuilder.AddColumn<string>(
            name: "failure_reason",
            table: "compliance_record",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "odometer_km",
            table: "compliance_record",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "place_address",
            table: "compliance_record",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "place_name",
            table: "compliance_record",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "result",
            table: "compliance_record",
            type: "text",
            nullable: false,
            defaultValue: "Passed");

        migrationBuilder.InsertData(
            table: "permission",
            columns: new[] { "id", "code", "created_at", "created_by", "description", "updated_at", "updated_by" },
            values: new object[] { new Guid("01a26e9e-e9c1-7d2e-826c-661a835154c3"), "vehicle:return", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Return a vehicle assigned to oneself", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });

        migrationBuilder.InsertData(
            table: "role_permission",
            columns: new[] { "id", "created_at", "created_by", "permission_id", "role_id", "updated_at", "updated_by" },
            values: new object[,]
            {
                { new Guid("01a26e9e-e9c1-7b84-8089-d398748490c6"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26e9e-e9c1-7d2e-826c-661a835154c3"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26e9e-e9c1-7cd2-8cb0-599613940ed6"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26e9e-e9c1-7d2e-826c-661a835154c3"), new Guid("01a23b86-f2ac-71a9-977f-13e72ed929fc"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26e9e-e9c1-7d6d-bc6d-26c2298831eb"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26e9e-e9c1-7d2e-826c-661a835154c3"), new Guid("01a23b86-f2ac-7def-b292-c8b84518faa1"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
            });

        migrationBuilder.CreateIndex(
            name: "ux_todo_tenant_id_vehicle_id_obligation_code_source_open",
            table: "todo",
            columns: new[] { "tenant_id", "vehicle_id", "obligation_code", "source" },
            unique: true,
            filter: "status = 'Open'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source",
            table: "todo",
            sql: "source IN ('DueItem', 'Manual', 'FailedInspection')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_compliance_record_limit",
            table: "compliance_record",
            sql: "(result = 'Failed' AND obligation_code IN ('Wof', 'Cof') AND expiry_date IS NULL AND end_odometer_km IS NULL AND failure_reason IS NOT NULL) OR (result = 'Passed' AND failure_reason IS NULL AND obligation_code = 'Ruc' AND expiry_date IS NULL AND end_odometer_km IS NOT NULL) OR (result = 'Passed' AND failure_reason IS NULL AND obligation_code <> 'Ruc' AND expiry_date IS NOT NULL AND end_odometer_km IS NULL AND expiry_date >= issued_on)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_compliance_record_result",
            table: "compliance_record",
            sql: "result IN ('Passed', 'Failed')");

        migrationBuilder.Sql(GiveReturn);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Fails, and undoes nothing, while there are failed inspections or to-dos from them: the previous version has no
        // place for them, and business data is not deleted (docs/database.md).
        migrationBuilder.Sql("DELETE FROM organisation_role_permission g USING permission p WHERE p.id = g.permission_id AND p.code = 'vehicle:return';");

        migrationBuilder.DropIndex(
            name: "ux_todo_tenant_id_vehicle_id_obligation_code_source_open",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_compliance_record_limit",
            table: "compliance_record");

        migrationBuilder.DropCheckConstraint(
            name: "ck_compliance_record_result",
            table: "compliance_record");

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26e9e-e9c1-7b84-8089-d398748490c6"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26e9e-e9c1-7cd2-8cb0-599613940ed6"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26e9e-e9c1-7d6d-bc6d-26c2298831eb"));

        migrationBuilder.DeleteData(
            table: "permission",
            keyColumn: "id",
            keyValue: new Guid("01a26e9e-e9c1-7d2e-826c-661a835154c3"));

        migrationBuilder.DropColumn(
            name: "failure_reason",
            table: "compliance_record");

        migrationBuilder.DropColumn(
            name: "odometer_km",
            table: "compliance_record");

        migrationBuilder.DropColumn(
            name: "place_address",
            table: "compliance_record");

        migrationBuilder.DropColumn(
            name: "place_name",
            table: "compliance_record");

        migrationBuilder.DropColumn(
            name: "result",
            table: "compliance_record");

        migrationBuilder.CreateIndex(
            name: "ux_todo_tenant_id_vehicle_id_obligation_code_open",
            table: "todo",
            columns: new[] { "tenant_id", "vehicle_id", "obligation_code" },
            unique: true,
            filter: "status = 'Open'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source",
            table: "todo",
            sql: "source IN ('DueItem', 'Manual')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_compliance_record_limit",
            table: "compliance_record",
            sql: "(obligation_code = 'Ruc' AND expiry_date IS NULL AND end_odometer_km IS NOT NULL) OR (obligation_code <> 'Ruc' AND expiry_date IS NOT NULL AND end_odometer_km IS NULL AND expiry_date >= issued_on)");
    }
}
