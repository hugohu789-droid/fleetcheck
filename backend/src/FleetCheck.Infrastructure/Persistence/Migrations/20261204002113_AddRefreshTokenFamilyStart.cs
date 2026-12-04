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
        // get their start from the rest of the family when rotated (RefreshTokens.FamilyStartFromSiblingsAsync).
        //
        // The UPDATEs change every row's xmin. A refresh by the previous version that loaded its token just
        // before them fails its save as a lost race, which is treated as reuse: that sign-in ends.
        // Only a refresh in flight at that instant is affected, and the cost is one sign-in, so this is
        // accepted rather than limiting the UPDATE (a live token is exactly the row such a refresh would hold).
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
