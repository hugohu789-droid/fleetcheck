using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

// Generated code passes arrays inline (docs/database.md, Migrations).
#pragma warning disable CA1814, CA1861

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddOrganisationRoles : Migration
{
    /// <summary>
    /// Gives each organisation its copies of the role templates, with their permissions, and moves each user onto the
    /// copy of the role they held. Safe to run again: only what is missing is added. A copy that has permissions is left
    /// alone, so nothing an Org Admin took away comes back. Run it again if the previous version, still running while
    /// this one deployed, created an organisation or a user (specs/roles-and-permissions.md, 3.5). The keys are UUID v4:
    /// PostgreSQL 17 has no v7 function, and only the index order of these few rows depends on it.
    /// </summary>
    public const string CopyTemplates =
        """
        INSERT INTO organisation_role (id, tenant_id, code, name, template_role_id, status, created_at, updated_at)
        SELECT gen_random_uuid(), t.id, r.code, r.name, r.id, 'Active', now(), now()
        FROM tenant t CROSS JOIN role r
        WHERE r.scope = 'Organisation'
          AND NOT EXISTS (SELECT 1 FROM organisation_role o WHERE o.tenant_id = t.id AND o.template_role_id = r.id);

        INSERT INTO organisation_role_permission (id, tenant_id, organisation_role_id, permission_id, created_at, updated_at)
        SELECT gen_random_uuid(), o.tenant_id, o.id, rp.permission_id, now(), now()
        FROM organisation_role o JOIN role_permission rp ON rp.role_id = o.template_role_id
        WHERE NOT EXISTS (SELECT 1 FROM organisation_role_permission p WHERE p.tenant_id = o.tenant_id AND p.organisation_role_id = o.id);

        UPDATE user_role u SET organisation_role_id = o.id
        FROM organisation_role o
        WHERE u.organisation_role_id IS NULL AND o.tenant_id = u.tenant_id AND o.template_role_id = u.role_id;
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a23b86-f2ad-7128-94d1-7cd0517e85fc"));

        migrationBuilder.AlterColumn<Guid>(
            name: "role_id",
            table: "user_role",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AddColumn<Guid>(
            name: "organisation_role_id",
            table: "user_role",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "organisation_role",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                template_role_id = table.Column<Guid>(type: "uuid", nullable: true),
                status = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_organisation_role", x => x.id);
                table.UniqueConstraint("ak_organisation_role_tenant_id_id", x => new { x.tenant_id, x.id });
                table.CheckConstraint("ck_organisation_role_status", "status IN ('Active', 'Disabled')");
                table.ForeignKey(
                    name: "fk_organisation_role_role_template_role_id",
                    column: x => x.template_role_id,
                    principalTable: "role",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organisation_role_tenant_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenant",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "organisation_role_permission",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                organisation_role_id = table.Column<Guid>(type: "uuid", nullable: false),
                permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_organisation_role_permission", x => x.id);
                table.ForeignKey(
                    name: "fk_organisation_role_permission_organisation_role_tenant_id_organisation_role_id",
                    columns: x => new { x.tenant_id, x.organisation_role_id },
                    principalTable: "organisation_role",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organisation_role_permission_permission_permission_id",
                    column: x => x.permission_id,
                    principalTable: "permission",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organisation_role_permission_tenant_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenant",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "permission",
            columns: new[] { "id", "code", "created_at", "created_by", "description", "updated_at", "updated_by" },
            values: new object[,]
            {
                { new Guid("01a26b79-e05d-738c-bb6e-1b606d57c197"), "role:write", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Create and edit the organisation's roles", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-76fa-b58a-35a2e349b0a8"), "role_template:manage", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit the role templates of new organisations", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7cae-9ba6-ae2837689877"), "vehicle:assign", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Assign vehicles to drivers and end assignments", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7ef0-9863-0d513cbee123"), "role:read", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "See the organisation's roles", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
            });

        migrationBuilder.InsertData(
            table: "role",
            columns: new[] { "id", "code", "created_at", "created_by", "is_system", "name", "scope", "updated_at", "updated_by" },
            values: new object[,]
            {
                { new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), "compliance_auditor", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, "Compliance Auditor", "Organisation", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), "fleet_manager", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, true, "Fleet Manager", "Organisation", new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
            });

        migrationBuilder.InsertData(
            table: "role_permission",
            columns: new[] { "id", "created_at", "created_by", "permission_id", "role_id", "updated_at", "updated_by" },
            values: new object[,]
            {
                { new Guid("01a26b79-e05d-7060-aebc-31333e466f95"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-76a1-b41c-a1923e00f0bd"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-71f6-a115-d1001565ba70"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-717e-9597-ac99844ad855"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-72d3-b4b4-1cd6ce25d570"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7521-b09b-0b1c47b002ae"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-72e3-b620-0755da075176"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-70f7-86e2-2f62b60027fa"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7343-8294-2c3bc0e1cfe8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26b79-e05d-7ef0-9863-0d513cbee123"), new Guid("01a23b86-f2ac-71a9-977f-13e72ed929fc"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-746e-b19c-e512a67a2b87"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-78f6-8336-99adc345499c"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-74a6-bbf0-6e6898c2c4ab"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7deb-bf86-cd25b92c46b4"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-74cb-9133-f5bdec14eed6"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-70f7-86e2-2f62b60027fa"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7532-9160-2a9e85329d3e"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-73ed-a83d-8feaa46d1fe7"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7553-93e2-8d095c84b81e"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7f07-90c2-5848b67d06ca"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7570-8087-70b72a8e8f29"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e31-9d1b-55055b3c8dcc"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-75a1-b34b-6ef1c7c80d77"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7944-98aa-7e34e61a0cbd"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-764b-9347-ac72c92bda34"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26b79-e05d-76fa-b58a-35a2e349b0a8"), new Guid("01a23b86-f2ac-71b7-8411-ff46dfb8b1d9"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-76bc-aabf-7d2a24acb18f"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-77bf-9259-4386d3f88a46"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7731-88d0-5e06ea923929"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e2c-95f9-5a2e92eff39c"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7759-bc6f-39d8bf4e7afb"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26b79-e05d-738c-bb6e-1b606d57c197"), new Guid("01a23b86-f2ac-71a9-977f-13e72ed929fc"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-778f-b587-0dc12e250b1f"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-705e-87ff-1ca7cd2fe5c4"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-788b-a6c3-caf6b410cdee"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7ba5-b637-1bcfbe0673b7"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-788c-acd4-3736f5a60dad"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-788b-8053-bc52e12b3189"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-78ac-a061-ba80135ce770"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e22-be6f-0360017c09c5"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7918-abc8-9002633c0f77"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26b79-e05d-7cae-9ba6-ae2837689877"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-797c-838f-9158123f84d1"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e22-be6f-0360017c09c5"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-79d6-8bd0-a18b61b500f9"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7e31-9d1b-55055b3c8dcc"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-79f7-b033-f578424eeea8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-76a1-b41c-a1923e00f0bd"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7a23-8215-e63673cf7f80"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7f07-90c2-5848b67d06ca"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7a96-8722-fa9346e9ef51"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-78f6-8336-99adc345499c"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7b54-a4ba-53d01953dec7"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26b79-e05d-7cae-9ba6-ae2837689877"), new Guid("01a23b86-f2ac-71a9-977f-13e72ed929fc"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7c83-9791-ee2411bc1bfc"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-70b8-ae6c-b6661f85583d"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7cfb-9fd5-210e36a01c7c"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-717e-9597-ac99844ad855"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7cfd-90e4-4e0932ea0ef7"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-75c2-aef0-0ad8094f1cf1"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7d32-8c6b-aa5528580cba"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a26b79-e05d-7ef0-9863-0d513cbee123"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7da0-b528-febfb7268546"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-77bf-9259-4386d3f88a46"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7da4-a98f-d6c7f149b6a6"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7b3c-a282-706553586fc8"), new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7ead-ba94-3f4cff641e5c"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7ba5-b637-1bcfbe0673b7"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7f16-9474-125d95c5bedb"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-73ed-a83d-8feaa46d1fe7"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7fd1-8c4c-92788dec3f72"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7911-b3ba-238302343bdd"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null },
                { new Guid("01a26b79-e05d-7ff5-936f-2d8e17a2ea3e"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-788b-8053-bc52e12b3189"), new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null }
            });

        migrationBuilder.CreateIndex(
            name: "ix_user_role_tenant_id_organisation_role_id",
            table: "user_role",
            columns: new[] { "tenant_id", "organisation_role_id" });

        migrationBuilder.CreateIndex(
            name: "ux_user_role_tenant_id_app_user_id_organisation_role_id",
            table: "user_role",
            columns: new[] { "tenant_id", "app_user_id", "organisation_role_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_organisation_role_tenant_id_code",
            table: "organisation_role",
            columns: new[] { "tenant_id", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_organisation_role_tenant_id_template_role_id",
            table: "organisation_role",
            columns: new[] { "tenant_id", "template_role_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_organisation_role_permission_tenant_id_permission_id",
            table: "organisation_role_permission",
            columns: new[] { "tenant_id", "permission_id" });

        migrationBuilder.CreateIndex(
            name: "ux_organisation_role_permission_tenant_id_organisation_role_id",
            table: "organisation_role_permission",
            columns: new[] { "tenant_id", "organisation_role_id", "permission_id" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_user_role_organisation_role_tenant_id_organisation_role_id",
            table: "user_role",
            columns: new[] { "tenant_id", "organisation_role_id" },
            principalTable: "organisation_role",
            principalColumns: new[] { "tenant_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.Sql(CopyTemplates);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_user_role_organisation_role_tenant_id_organisation_role_id",
            table: "user_role");

        migrationBuilder.DropTable(
            name: "organisation_role_permission");

        migrationBuilder.DropTable(
            name: "organisation_role");

        migrationBuilder.DropIndex(
            name: "ix_user_role_tenant_id_organisation_role_id",
            table: "user_role");

        migrationBuilder.DropIndex(
            name: "ux_user_role_tenant_id_app_user_id_organisation_role_id",
            table: "user_role");

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7060-aebc-31333e466f95"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-71f6-a115-d1001565ba70"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-72d3-b4b4-1cd6ce25d570"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-72e3-b620-0755da075176"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7343-8294-2c3bc0e1cfe8"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-746e-b19c-e512a67a2b87"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-74a6-bbf0-6e6898c2c4ab"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-74cb-9133-f5bdec14eed6"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7532-9160-2a9e85329d3e"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7553-93e2-8d095c84b81e"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7570-8087-70b72a8e8f29"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-75a1-b34b-6ef1c7c80d77"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-764b-9347-ac72c92bda34"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-76bc-aabf-7d2a24acb18f"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7731-88d0-5e06ea923929"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7759-bc6f-39d8bf4e7afb"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-778f-b587-0dc12e250b1f"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-788b-a6c3-caf6b410cdee"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-788c-acd4-3736f5a60dad"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-78ac-a061-ba80135ce770"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7918-abc8-9002633c0f77"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-797c-838f-9158123f84d1"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-79d6-8bd0-a18b61b500f9"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-79f7-b033-f578424eeea8"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7a23-8215-e63673cf7f80"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7a96-8722-fa9346e9ef51"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7b54-a4ba-53d01953dec7"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7c83-9791-ee2411bc1bfc"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7cfb-9fd5-210e36a01c7c"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7cfd-90e4-4e0932ea0ef7"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7d32-8c6b-aa5528580cba"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7da0-b528-febfb7268546"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7da4-a98f-d6c7f149b6a6"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7ead-ba94-3f4cff641e5c"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7f16-9474-125d95c5bedb"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7fd1-8c4c-92788dec3f72"));

        migrationBuilder.DeleteData(
            table: "role_permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7ff5-936f-2d8e17a2ea3e"));

        migrationBuilder.DeleteData(
            table: "permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-738c-bb6e-1b606d57c197"));

        migrationBuilder.DeleteData(
            table: "permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-76fa-b58a-35a2e349b0a8"));

        migrationBuilder.DeleteData(
            table: "permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7cae-9ba6-ae2837689877"));

        migrationBuilder.DeleteData(
            table: "permission",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-7ef0-9863-0d513cbee123"));

        migrationBuilder.DeleteData(
            table: "role",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-72c8-844a-ba23e6ae8e82"));

        migrationBuilder.DeleteData(
            table: "role",
            keyColumn: "id",
            keyValue: new Guid("01a26b79-e05d-74ae-9741-ed091be2dcf8"));

        migrationBuilder.DropColumn(
            name: "organisation_role_id",
            table: "user_role");

        migrationBuilder.AlterColumn<Guid>(
            name: "role_id",
            table: "user_role",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.InsertData(
            table: "role_permission",
            columns: new[] { "id", "created_at", "created_by", "permission_id", "role_id", "updated_at", "updated_by" },
            values: new object[] { new Guid("01a23b86-f2ad-7128-94d1-7cd0517e85fc"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new Guid("01a23b86-f2ac-7f07-90c2-5848b67d06ca"), new Guid("01a23b86-f2ac-7def-b292-c8b84518faa1"), new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
    }
}
