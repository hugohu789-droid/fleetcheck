using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddUserProfileFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "disabled_at",
            table: "app_user",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "disabled_by",
            table: "app_user",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "job_title",
            table: "app_user",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "phone",
            table: "app_user",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "disabled_at",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "disabled_by",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "job_title",
            table: "app_user");

        migrationBuilder.DropColumn(
            name: "phone",
            table: "app_user");
    }
}
