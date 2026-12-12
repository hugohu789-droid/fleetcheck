using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("app_user", t => t.HasCheckConstraint("ck_app_user_status", EnumCheck.Sql<UserStatus>("status")));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(u => u.TenantId);
        builder.Property(u => u.Email).IsRequired();
        builder.Property(u => u.DisplayName).IsRequired();
        builder.Property(u => u.PasswordHash).IsRequired().IsAuditHidden();
        builder.Property(u => u.Status).HasConversion<string>();

        // False for every row written before the column existed, and by any writer that does not set it:
        // only the demo seeder sets it (FR-A4).
        builder.Property(u => u.IsDemo).HasDefaultValue(false);

        // False for the users written before the column existed: they chose their own password or are shared demo accounts.
        builder.Property(u => u.MustChangePassword).HasDefaultValue(false);

        // Nullable: optional profile fields (FR-U1); null when not given, and for the users written before the
        // columns existed. Their lengths are checked in Domain (UserFields).
        builder.Property(u => u.Phone);
        builder.Property(u => u.JobTitle);

        // Nullable: the user is active, or was disabled before the columns were added. DisabledBy has no foreign key:
        // it may name an Org Admin (app_user) or, once the Super Admin manages users (task 3), a platform user, and it
        // is a record of who did it, kept if that account changes.
        builder.Property(u => u.DisabledAt);
        builder.Property(u => u.DisabledBy);

        // Lists an organisation's users by email. Email is also unique across all organisations, through
        // ux_app_user_lower_email on lower(email): login is by email alone (FR-A1). EF Core cannot model
        // an index on an expression, so the migration creates it with SQL (docs/database.md, exceptions).
        builder.HasIndex(u => new { u.TenantId, u.Email }).IsUnique();

        // (tenant_id, id) is the target of user_role's foreign key, so the database itself refuses a
        // role row whose tenant_id is not its user's (SPEC 7.1 rule 3).
        builder.HasAlternateKey(u => new { u.TenantId, u.Id });
    }
}

internal sealed class PlatformUserConfiguration : IEntityTypeConfiguration<PlatformUser>
{
    public void Configure(EntityTypeBuilder<PlatformUser> builder)
    {
        builder.ToTable("platform_user", t => t.HasCheckConstraint("ck_platform_user_status", EnumCheck.Sql<UserStatus>("status")));
        builder.Property(u => u.Email).IsRequired();
        builder.Property(u => u.DisplayName).IsRequired();
        builder.Property(u => u.PasswordHash).IsRequired().IsAuditHidden();
        builder.Property(u => u.Status).HasConversion<string>();

        // False for every row written before the column existed, and by any writer that does not set it:
        // only the demo seeder sets it (FR-A4).
        builder.Property(u => u.IsDemo).HasDefaultValue(false);

        // Email is unique through ux_platform_user_lower_email on lower(email), created with SQL by the
        // migration (see AppUserConfiguration). No index spans platform_user and app_user: the code that
        // creates users (FR-U1, not built yet) must refuse a duplicate between them, and until then sign-in
        // refuses an email found in both.
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("user_role");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId);

        // Composite: the user must belong to the same organisation as the row (see AppUserConfiguration).
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(r => new { r.TenantId, r.AppUserId })
            .HasPrincipalKey(u => new { u.TenantId, u.Id });

        // Composite: the role must be one of the same organisation's (SPEC 7.1 rule 3). Nullable: the version before
        // organisation roles, still running while this one deploys, does not write it.
        builder.HasOne<Domain.Authorization.OrganisationRole>().WithMany()
            .HasForeignKey(r => new { r.TenantId, r.OrganisationRoleId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id });

        // Nullable: null for an organisation's own role, which has no template (UserRole.RoleId).
        builder.HasOne<Domain.Authorization.Role>().WithMany().HasForeignKey(r => r.RoleId);

        // A user holds a role once. Also the index for both foreign keys that start with tenant_id.
        builder.HasIndex(r => new { r.TenantId, r.AppUserId, r.OrganisationRoleId }).IsUnique();
        builder.HasIndex(r => new { r.TenantId, r.AppUserId, r.RoleId }).IsUnique();
        builder.HasIndex(r => new { r.TenantId, r.OrganisationRoleId });
        builder.HasIndex(r => new { r.TenantId, r.RoleId });
    }
}

internal sealed class PlatformUserRoleConfiguration : IEntityTypeConfiguration<PlatformUserRole>
{
    public void Configure(EntityTypeBuilder<PlatformUserRole> builder)
    {
        builder.ToTable("platform_user_role");
        builder.HasOne<PlatformUser>().WithMany().HasForeignKey(r => r.PlatformUserId);
        builder.HasOne<Domain.Authorization.Role>().WithMany().HasForeignKey(r => r.RoleId);
        builder.HasIndex(r => new { r.PlatformUserId, r.RoleId }).IsUnique();
        builder.HasIndex(r => r.RoleId);
    }
}
