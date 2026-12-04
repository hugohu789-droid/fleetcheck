using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddRefreshTokenFamilyStart : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "family_started_at",
            table: "refresh_token",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "family_started_at",
            table: "platform_refresh_token",
            type: "timestamp with time zone",
            nullable: true);

        // Tokens issued before this column existed: their family started when its first token was
        // created. Tokens the previous version writes after this runs, during the deploy, stay null and
        // count from their own issue time (RefreshTokenBase.FamilyStart).
        migrationBuilder.Sql(
            """
            UPDATE refresh_token AS t
            SET family_started_at = f.started_at
            FROM (SELECT family_id, min(created_at) AS started_at FROM refresh_token GROUP BY family_id) AS f
            WHERE t.family_id = f.family_id;
            """);
        migrationBuilder.Sql(
            """
            UPDATE platform_refresh_token AS t
            SET family_started_at = f.started_at
            FROM (SELECT family_id, min(created_at) AS started_at FROM platform_refresh_token GROUP BY family_id) AS f
            WHERE t.family_id = f.family_id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "family_started_at",
            table: "refresh_token");

        migrationBuilder.DropColumn(
            name: "family_started_at",
            table: "platform_refresh_token");
    }
}
