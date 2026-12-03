using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Authorization;
using FleetCheck.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

// Roles, permissions and grants are platform reference data, not tenant-owned, and are seeded here
// (HasData) so every environment gets the same rows from the migrations (docs/database.md).

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permission");
        builder.Property(p => p.Code).IsRequired();
        builder.Property(p => p.Description).IsRequired();
        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasData(Permissions.All.Select(p => new
        {
            Id = RbacSeed.PermissionId(p.Code),
            p.Code,
            p.Description,
            CreatedAt = RbacSeed.SeededAt,
            UpdatedAt = RbacSeed.SeededAt,
        }));
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("role", t => t.HasCheckConstraint("ck_role_scope", EnumCheck.Sql<RoleScope>("scope")));
        builder.Property(r => r.Code).IsRequired();
        builder.Property(r => r.Name).IsRequired();
        builder.Property(r => r.Scope).HasConversion<string>();
        builder.HasIndex(r => r.Code).IsUnique();
        builder.HasData(SystemRoles.All.Select(r => new
        {
            Id = RbacSeed.RoleId(r.Code),
            r.Code,
            r.Name,
            r.Scope,
            IsSystem = true,
            CreatedAt = RbacSeed.SeededAt,
            UpdatedAt = RbacSeed.SeededAt,
        }));
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permission");
        builder.HasOne<Role>().WithMany().HasForeignKey(rp => rp.RoleId);
        builder.HasOne<Permission>().WithMany().HasForeignKey(rp => rp.PermissionId);
        builder.HasIndex(rp => new { rp.RoleId, rp.PermissionId }).IsUnique();
        builder.HasIndex(rp => rp.PermissionId);
        builder.HasData(RbacSeed.Grants().Select(g => new
        {
            g.Id,
            g.RoleId,
            g.PermissionId,
            CreatedAt = RbacSeed.SeededAt,
            UpdatedAt = RbacSeed.SeededAt,
        }));
    }
}
