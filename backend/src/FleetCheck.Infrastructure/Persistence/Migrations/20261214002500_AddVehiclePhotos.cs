using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <summary>
/// Vehicle photos (specs/vehicles.md, "Vehicle photos"): a file can belong to a vehicle itself. No existing row changes.
/// </summary>
public partial class AddVehiclePhotos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_attachment_owner",
            table: "attachment");

        migrationBuilder.AddColumn<Guid>(
            name: "vehicle_id",
            table: "attachment",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_attachment_tenant_id_vehicle_id",
            table: "attachment",
            columns: new[] { "tenant_id", "vehicle_id" });

        migrationBuilder.AddCheckConstraint(
            name: "ck_attachment_owner",
            table: "attachment",
            sql: "num_nonnulls(log_entry_id, compliance_record_id, vehicle_id) = 1");

        migrationBuilder.AddForeignKey(
            name: "fk_attachment_vehicle_tenant_id_vehicle_id",
            table: "attachment",
            columns: new[] { "tenant_id", "vehicle_id" },
            principalTable: "vehicle",
            principalColumns: new[] { "tenant_id", "id" },
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_attachment_vehicle_tenant_id_vehicle_id",
            table: "attachment");

        migrationBuilder.DropIndex(
            name: "ix_attachment_tenant_id_vehicle_id",
            table: "attachment");

        migrationBuilder.DropCheckConstraint(
            name: "ck_attachment_owner",
            table: "attachment");

        migrationBuilder.DropColumn(
            name: "vehicle_id",
            table: "attachment");

        migrationBuilder.AddCheckConstraint(
            name: "ck_attachment_owner",
            table: "attachment",
            sql: "num_nonnulls(log_entry_id, compliance_record_id) = 1");
    }
}
