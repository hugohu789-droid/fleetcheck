using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FleetCheck.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddOrganisationDetails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_security_log_reason",
            table: "security_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_platform_security_log_reason",
            table: "platform_security_log");

        migrationBuilder.CreateSequence<int>(
            name: "tenant_code_seq");

        migrationBuilder.AddColumn<string>(
            name: "billing_email",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "code",
            table: "tenant",
            type: "text",
            nullable: false,
            defaultValueSql: "'FC-' || lpad(nextval('tenant_code_seq')::text, 4, '0')");

        migrationBuilder.AddColumn<string>(
            name: "currency",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "gst_number",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "internal_notes",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "jurisdiction_code",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "legal_name",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "nzbn",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "physical_city",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "physical_country",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "physical_line1",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "physical_line2",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "physical_postcode",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "physical_region",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "postal_city",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "postal_country",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "postal_line1",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "postal_line2",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "postal_postcode",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "postal_region",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "primary_contact_email",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "primary_contact_name",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "primary_contact_phone",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "status",
            table: "tenant",
            type: "text",
            nullable: false,
            defaultValue: "Active");

        migrationBuilder.AddColumn<string>(
            name: "status_reason",
            table: "tenant",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "must_change_password",
            table: "app_user",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "ux_tenant_code",
            table: "tenant",
            column: "code",
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_tenant_jurisdiction_code",
            table: "tenant",
            sql: "jurisdiction_code IN ('NZ', 'AU-NSW')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_tenant_status",
            table: "tenant",
            sql: "status IN ('Trial', 'Active', 'Suspended', 'Cancelled')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_security_log_reason",
            table: "security_log",
            sql: "(event = 'SignInRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'NoAccount', 'AmbiguousEmail', 'WrongPassword', 'InactiveAccount', 'PasswordChangedDuringSignIn', 'OrganisationInactive', 'RateLimited')) OR (event = 'PasswordChangeRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'AccountNotFound', 'DemoAccount', 'WrongCurrentPassword', 'RateLimited')) OR (event NOT IN ('SignInRefused', 'PasswordChangeRefused') AND reason IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_platform_security_log_reason",
            table: "platform_security_log",
            sql: "(event = 'SignInRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'NoAccount', 'AmbiguousEmail', 'WrongPassword', 'InactiveAccount', 'PasswordChangedDuringSignIn', 'OrganisationInactive', 'RateLimited')) OR (event = 'PasswordChangeRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'AccountNotFound', 'DemoAccount', 'WrongCurrentPassword', 'RateLimited')) OR (event NOT IN ('SignInRefused', 'PasswordChangeRefused') AND reason IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_tenant_code",
            table: "tenant");

        migrationBuilder.DropCheckConstraint(
            name: "ck_tenant_jurisdiction_code",
            table: "tenant");

        migrationBuilder.DropCheckConstraint(
            name: "ck_tenant_status",
            table: "tenant");

        migrationBuilder.DropCheckConstraint(
            name: "ck_security_log_reason",
            table: "security_log");

        migrationBuilder.DropCheckConstraint(
            name: "ck_platform_security_log_reason",
            table: "platform_security_log");

        migrationBuilder.DropColumn(
            name: "billing_email",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "code",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "currency",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "gst_number",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "internal_notes",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "jurisdiction_code",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "legal_name",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "nzbn",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "physical_city",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "physical_country",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "physical_line1",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "physical_line2",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "physical_postcode",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "physical_region",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "postal_city",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "postal_country",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "postal_line1",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "postal_line2",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "postal_postcode",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "postal_region",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "primary_contact_email",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "primary_contact_name",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "primary_contact_phone",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "status",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "status_reason",
            table: "tenant");

        migrationBuilder.DropColumn(
            name: "must_change_password",
            table: "app_user");

        migrationBuilder.DropSequence(
            name: "tenant_code_seq");

        migrationBuilder.AddCheckConstraint(
            name: "ck_security_log_reason",
            table: "security_log",
            sql: "(event = 'SignInRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'NoAccount', 'AmbiguousEmail', 'WrongPassword', 'InactiveAccount', 'PasswordChangedDuringSignIn', 'RateLimited')) OR (event = 'PasswordChangeRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'AccountNotFound', 'DemoAccount', 'WrongCurrentPassword', 'RateLimited')) OR (event NOT IN ('SignInRefused', 'PasswordChangeRefused') AND reason IS NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_platform_security_log_reason",
            table: "platform_security_log",
            sql: "(event = 'SignInRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'NoAccount', 'AmbiguousEmail', 'WrongPassword', 'InactiveAccount', 'PasswordChangedDuringSignIn', 'RateLimited')) OR (event = 'PasswordChangeRefused' AND reason IS NOT NULL AND reason IN ('InvalidRequest', 'AccountNotFound', 'DemoAccount', 'WrongCurrentPassword', 'RateLimited')) OR (event NOT IN ('SignInRefused', 'PasswordChangeRefused') AND reason IS NULL)");
    }
}
