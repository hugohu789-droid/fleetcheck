using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <summary>
/// Receipts and photos (specs/maintenance-and-usage.md, "Vehicle log", task 3): the files of entries and records, and each
/// organisation's size limit, 1 MB for every one already there.
/// </summary>
public partial class AddAttachments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "max_file_size_mb",
            table: "tenant",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddUniqueConstraint(
            name: "ak_log_entry_tenant_id_id",
            table: "log_entry",
            columns: new[] { "tenant_id", "id" });

        migrationBuilder.CreateTable(
            name: "attachment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                log_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                compliance_record_id = table.Column<Guid>(type: "uuid", nullable: true),
                file_name = table.Column<string>(type: "text", nullable: false),
                type = table.Column<string>(type: "text", nullable: false),
                size = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_attachment", x => x.id);
                table.CheckConstraint("ck_attachment_owner", "num_nonnulls(log_entry_id, compliance_record_id) = 1");
                table.CheckConstraint("ck_attachment_size", "size > 0");
                table.CheckConstraint("ck_attachment_status", "status IN ('Active', 'Removed')");
                table.CheckConstraint("ck_attachment_type", "type IN ('Jpeg', 'Png')");
                table.ForeignKey(
                    name: "fk_attachment_compliance_record_tenant_id_compliance_record_id",
                    columns: x => new { x.tenant_id, x.compliance_record_id },
                    principalTable: "compliance_record",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_attachment_log_entry_tenant_id_log_entry_id",
                    columns: x => new { x.tenant_id, x.log_entry_id },
                    principalTable: "log_entry",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_attachment_tenant_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenant",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_tenant_max_file_size_mb",
            table: "tenant",
            sql: "max_file_size_mb BETWEEN 1 AND 10");

        migrationBuilder.CreateIndex(
            name: "ix_attachment_tenant_id_compliance_record_id",
            table: "attachment",
            columns: new[] { "tenant_id", "compliance_record_id" });

        migrationBuilder.CreateIndex(
            name: "ix_attachment_tenant_id_log_entry_id",
            table: "attachment",
            columns: new[] { "tenant_id", "log_entry_id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "attachment");

        migrationBuilder.DropCheckConstraint(
            name: "ck_tenant_max_file_size_mb",
            table: "tenant");

        migrationBuilder.DropUniqueConstraint(
            name: "ak_log_entry_tenant_id_id",
            table: "log_entry");

        migrationBuilder.DropColumn(
            name: "max_file_size_mb",
            table: "tenant");
    }
}
