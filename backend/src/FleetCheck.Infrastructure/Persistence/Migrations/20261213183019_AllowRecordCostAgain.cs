using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <summary>
/// A compliance record has at most one cost that is not removed, so a removed one can be added again
/// (specs/maintenance-and-usage.md, "Vehicle log"). No row changes.
/// </summary>
public partial class AllowRecordCostAgain : Migration
{
    private const string _index = "ux_log_entry_tenant_id_compliance_record_id";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: _index, table: "log_entry");

        migrationBuilder.CreateIndex(
            name: _index,
            table: "log_entry",
            columns: new[] { "tenant_id", "compliance_record_id" },
            unique: true,
            filter: "status = 'Active'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Fails, and undoes nothing, once a removed cost was added again: the record then has two rows.
        migrationBuilder.DropIndex(name: _index, table: "log_entry");

        migrationBuilder.CreateIndex(
            name: _index,
            table: "log_entry",
            columns: new[] { "tenant_id", "compliance_record_id" },
            unique: true);
    }
}
