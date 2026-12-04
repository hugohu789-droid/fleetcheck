using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddUserIsDemo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "is_demo",
            table: "platform_user",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "is_demo",
            table: "app_user",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "is_demo",
            table: "platform_user");

        migrationBuilder.DropColumn(
            name: "is_demo",
            table: "app_user");
    }
}
