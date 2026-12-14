using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <summary>
/// Driver licences and their reminder (specs/vehicles.md): the expiry date on the driver, and a to-do that belongs to a
/// driver instead of a vehicle. No existing row changes.
/// </summary>
public partial class AddDriverLicences : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source",
            table: "todo");

        migrationBuilder.AlterColumn<Guid>(
            name: "vehicle_id",
            table: "todo",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<Guid>(
            name: "driver_id",
            table: "todo",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "licence_expires_on",
            table: "driver",
            type: "date",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_todo_tenant_id_driver_id",
            table: "todo",
            columns: new[] { "tenant_id", "driver_id" });

        migrationBuilder.CreateIndex(
            name: "ux_todo_tenant_id_driver_id_source_open_driver_licence",
            table: "todo",
            columns: new[] { "tenant_id", "driver_id", "source" },
            unique: true,
            filter: "status = 'Open' AND source = 'DriverLicence'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source",
            table: "todo",
            sql: "source IN ('DueItem', 'Manual', 'FailedInspection', 'Service', 'DriverLicence')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_vehicle_or_driver",
            table: "todo",
            sql: "CASE WHEN source = 'DriverLicence' THEN driver_id IS NOT NULL AND vehicle_id IS NULL ELSE vehicle_id IS NOT NULL AND driver_id IS NULL END");

        migrationBuilder.AddForeignKey(
            name: "fk_todo_driver_tenant_id_driver_id",
            table: "todo",
            columns: new[] { "tenant_id", "driver_id" },
            principalTable: "driver",
            principalColumns: new[] { "tenant_id", "id" },
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_todo_driver_tenant_id_driver_id",
            table: "todo");

        migrationBuilder.DropIndex(
            name: "ix_todo_tenant_id_driver_id",
            table: "todo");

        migrationBuilder.DropIndex(
            name: "ux_todo_tenant_id_driver_id_source_open_driver_licence",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_source",
            table: "todo");

        migrationBuilder.DropCheckConstraint(
            name: "ck_todo_vehicle_or_driver",
            table: "todo");

        migrationBuilder.DropColumn(
            name: "driver_id",
            table: "todo");

        migrationBuilder.DropColumn(
            name: "licence_expires_on",
            table: "driver");

        migrationBuilder.AlterColumn<Guid>(
            name: "vehicle_id",
            table: "todo",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_todo_source",
            table: "todo",
            sql: "source IN ('DueItem', 'Manual', 'FailedInspection', 'Service')");
    }
}
