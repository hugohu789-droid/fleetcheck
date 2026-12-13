using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1814, CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <summary>
/// The vehicle log's entries (specs/maintenance-and-usage.md, "Vehicle log", task 2), the to-do of the next service, and
/// the Driver's permissions for both.
/// </summary>
public partial class AddLogEntries : Migration
{
    /// <summary>
    /// The four permissions for the organisations' copies of the Driver template, found by their link to it: a copy may
    /// have another name, and a role of the organisation's own may be called Driver. Only for a copy that still has
    /// <c>vehicle:read</c>, without which no entry can be reached. Safe to run twice.
    /// </summary>
    public const string GiveDriversTheLog =
        """
        INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
        SELECT gen_random_uuid(), o.tenant_id, o.id, p.id, now(), now()
        FROM organisation_role o
        JOIN role r ON r.id = o.template_role_id AND r.code = 'driver'
        JOIN permission p ON p.code IN ('cost:read', 'cost:write', 'maintenance:read', 'maintenance:write')
        WHERE EXISTS (SELECT 1 FROM organisation_role_permission v JOIN permission vp ON vp.id = v.permission_id WHERE v.tenant_id = o.tenant_id AND v.organisation_role_id = o.id AND vp.code = 'vehicle:read')
          AND NOT EXISTS (SELECT 1 FROM organisation_role_permission g WHERE g.tenant_id = o.tenant_id AND g.organisation_role_id = o.id AND g.permission_id = p.id);
        """;

    // The Super Admin may have given the template some of them already: the rows below would then break the unique index.
    private const string _clearTemplate =
        """
        DELETE FROM role_permission g USING role r, permission p
        WHERE r.id = g.role_id AND p.id = g.permission_id AND r.code = 'driver'
          AND p.code IN ('cost:read', 'cost:write', 'maintenance:read', 'maintenance:write');
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source",
            table: "todo");

        migrationBuilder.AlterColumn<string>(
            name: "obligation_code",
            table: "todo",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text");

        migrationBuilder.AddColumn<DateOnly>(
            name: "next_service_date",
            table: "todo",
            type: "date",
            nullable: true);

        migrationBuilder.AddUniqueConstraint(
            name: "ak_compliance_record_tenant_id_id",
            table: "compliance_record",
            columns: new[] { "tenant_id", "id" });

        migrationBuilder.CreateTable(
            name: "log_entry",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                compliance_record_id = table.Column<Guid>(type: "uuid", nullable: true),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(12,2)", nullable: true),
                gst_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: true),
                currency = table.Column<string>(type: "char(3)", nullable: false),
                payment_method = table.Column<string>(type: "text", nullable: false),
                supplier = table.Column<string>(type: "text", nullable: true),
                odometer_km = table.Column<int>(type: "integer", nullable: true),
                notes = table.Column<string>(type: "text", nullable: true),
                litres = table.Column<decimal>(type: "numeric(8,3)", nullable: true),
                is_full_tank = table.Column<bool>(type: "boolean", nullable: true),
                kwh = table.Column<decimal>(type: "numeric(8,3)", nullable: true),
                charging_place = table.Column<string>(type: "text", nullable: true),
                description = table.Column<string>(type: "text", nullable: true),
                next_service_date = table.Column<DateOnly>(type: "date", nullable: true),
                next_service_km = table.Column<int>(type: "integer", nullable: true),
                title = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_log_entry", x => x.id);
                table.CheckConstraint("ck_log_entry_amount", "(amount IS NULL AND gst_amount IS NULL) OR (amount >= 0 AND (gst_amount IS NULL OR gst_amount BETWEEN 0 AND amount))");
                table.CheckConstraint("ck_log_entry_charging_place", "charging_place IN ('Home', 'Work', 'Public')");
                table.CheckConstraint("ck_log_entry_compliance_record", "(type = 'Compliance') = (compliance_record_id IS NOT NULL)");
                table.CheckConstraint("ck_log_entry_payment_method", "payment_method IN ('Company', 'Personal')");
                table.CheckConstraint("ck_log_entry_status", "status IN ('Active', 'Removed')");
                table.CheckConstraint("ck_log_entry_type", "type IN ('Fuel', 'Charging', 'Service', 'Repair', 'Tyres', 'Tolls', 'Parking', 'Insurance', 'Cleaning', 'Other', 'Compliance')");
                table.ForeignKey(
                    name: "fk_log_entry_compliance_record_tenant_id_compliance_record_id",
                    columns: x => new { x.tenant_id, x.compliance_record_id },
                    principalTable: "compliance_record",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_log_entry_tenant_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenant",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_log_entry_vehicle_tenant_id_vehicle_id",
                    columns: x => new { x.tenant_id, x.vehicle_id },
                    principalTable: "vehicle",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.Sql(_clearTemplate);

        migrationBuilder.InsertData(
            table: "role_permission",
            columns: new[] { "id", "created_at", "created_by", "permission_id", "role_id", "updated_at", "updated_by" },
            values: new object[,]
            {
                { new Guid("01a26f36-e9b0-76bb-8c8d-96f8a194d61d"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e31-9d1b-55055b3c8dcc"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26f36-e9b0-7ab2-9906-ae34dc0a2442"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7944-98aa-7e34e61a0cbd"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26f36-e9b0-7d5c-b324-6f04b9a0877d"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-70b8-ae6c-b6661f85583d"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26f36-e9b0-7dd7-a5bd-eb0d387d9ebe"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-78f6-8336-99adc345499c"), new Guid("01a26dba-56f1-73a5-a47e-3580f7fb2aa4"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
            });

        migrationBuilder.CreateIndex(
            name: "ux_todo_tenant_id_vehicle_id_source_open_service",
            table: "todo",
            columns: new[] { "tenant_id", "vehicle_id", "source" },
            unique: true,
            filter: "status = 'Open' AND source = 'Service'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source",
            table: "todo",
            sql: "source IN ('DueItem', 'Manual', 'FailedInspection', 'Service')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source_obligation_code",
            table: "todo",
            sql: "obligation_code IS NOT NULL OR source NOT IN ('DueItem', 'FailedInspection')");

        migrationBuilder.CreateIndex(
            name: "ix_log_entry_tenant_id_date",
            table: "log_entry",
            columns: new[] { "tenant_id", "date" });

        migrationBuilder.CreateIndex(
            name: "ix_log_entry_tenant_id_vehicle_id_date",
            table: "log_entry",
            columns: new[] { "tenant_id", "vehicle_id", "date" });

        migrationBuilder.CreateIndex(
            name: "ux_log_entry_tenant_id_compliance_record_id",
            table: "log_entry",
            columns: new[] { "tenant_id", "compliance_record_id" },
            unique: true);

        migrationBuilder.Sql(GiveDriversTheLog);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Fails, and undoes nothing, while there are service to-dos: the previous version has no place for them. The
        // organisations' copies keep the four permissions: it knows them, and which ones a copy had before is not recorded.
        migrationBuilder.DropTable(
            name: "log_entry");

        migrationBuilder.DropIndex(
            name: "ux_todo_tenant_id_vehicle_id_source_open_service",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source_obligation_code",
            table: "todo");

        migrationBuilder.DropUniqueConstraint(
            name: "ak_compliance_record_tenant_id_id",
            table: "compliance_record");

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26f36-e9b0-76bb-8c8d-96f8a194d61d"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26f36-e9b0-7ab2-9906-ae34dc0a2442"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26f36-e9b0-7d5c-b324-6f04b9a0877d"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26f36-e9b0-7dd7-a5bd-eb0d387d9ebe"));

        migrationBuilder.DropColumn(
            name: "next_service_date",
            table: "todo");

        migrationBuilder.AlterColumn<string>(
            name: "obligation_code",
            table: "todo",
            type: "text",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source",
            table: "todo",
            sql: "source IN ('DueItem', 'Manual', 'FailedInspection')");
    }
}
