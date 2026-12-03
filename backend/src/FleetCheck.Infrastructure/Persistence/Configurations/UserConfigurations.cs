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
        builder.Property(u => u.PasswordHash).IsRequired();
        builder.Property(u => u.Status).HasConversion<string>();

        // Unique within the organisation; Domain lower-cases the address, so case does not matter.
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
        builder.Property(u => u.PasswordHash).IsRequired();
        builder.Property(u => u.Status).HasConversion<string>();
        builder.HasIndex(u => u.Email).IsUnique();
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
        builder.HasOne<Domain.Authorization.Role>().WithMany().HasForeignKey(r => r.RoleId);

        // A user holds a role once. Also the index for both foreign keys that start with tenant_id.
        builder.HasIndex(r => new { r.TenantId, r.AppUserId, r.RoleId }).IsUnique();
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
