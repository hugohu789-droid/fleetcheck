using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Tenants;
using FleetCheck.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

// Permissions, the platform role, the role templates and their grants are platform data, not tenant-owned, and are seeded
// here (HasData) so every environment starts with the same rows (docs/database.md). The Super Admin edits the templates
// afterwards, so a later migration that adds a grant to one must not assume it is missing (ON CONFLICT DO NOTHING).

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
        builder.ToTable("role", t =>
        {
            t.HasCheckConstraint("ck_role_scope", EnumCheck.Sql<RoleScope>("scope"));
            t.HasCheckConstraint("ck_role_vehicle_scope", EnumCheck.Sql<VehicleScope>("vehicle_scope"));
        });
        builder.Property(r => r.Code).IsRequired();
        builder.Property(r => r.Name).IsRequired();
        builder.Property(r => r.Scope).HasConversion<string>();
        builder.Property(r => r.VehicleScope).HasConversion<string>().HasDefaultValue(VehicleScope.All);
        builder.HasIndex(r => r.Code).IsUnique();
        builder.HasData(SystemRoles.All.Select(r => new
        {
            Id = RbacSeed.RoleId(r.Code),
            r.Code,
            r.Name,
            r.Scope,
            r.VehicleScope,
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

internal sealed class OrganisationRoleConfiguration : IEntityTypeConfiguration<OrganisationRole>
{
    public void Configure(EntityTypeBuilder<OrganisationRole> builder)
    {
        builder.ToTable("organisation_role", t =>
        {
            t.HasCheckConstraint("ck_organisation_role_status", EnumCheck.Sql<OrganisationRoleStatus>("status"));
            t.HasCheckConstraint("ck_organisation_role_vehicle_scope", EnumCheck.Sql<VehicleScope>("vehicle_scope"));
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId);
        builder.Property(r => r.Code).IsRequired();
        builder.Property(r => r.Name).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>();

        // A default, so that the previous version, which does not know the column, can still add an organisation while
        // this one deploys.
        builder.Property(r => r.VehicleScope).HasConversion<string>().HasDefaultValue(VehicleScope.All);

        // Nullable: null for the organisation's own role, which was not copied from a template.
        builder.HasOne<Role>().WithMany().HasForeignKey(r => r.TemplateRoleId);

        // One copy of a template per organisation; also the foreign key's index.
        builder.HasIndex(r => new { r.TenantId, r.TemplateRoleId }).IsUnique();
        builder.HasIndex(r => new { r.TenantId, r.Code }).IsUnique();

        // The target of the composite foreign keys below and of user_role (SPEC 7.1 rule 3).
        builder.HasAlternateKey(r => new { r.TenantId, r.Id });
    }
}

internal sealed class OrganisationRolePermissionConfiguration : IEntityTypeConfiguration<OrganisationRolePermission>
{
    public void Configure(EntityTypeBuilder<OrganisationRolePermission> builder)
    {
        builder.ToTable("organisation_role_permission");
        builder.HasOne<Tenant>().WithMany().HasForeignKey(rp => rp.TenantId);

        // Composite: the role must belong to the same organisation as the row.
        builder.HasOne<OrganisationRole>().WithMany()
            .HasForeignKey(rp => new { rp.TenantId, rp.OrganisationRoleId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id });
        builder.HasOne<Permission>().WithMany().HasForeignKey(rp => rp.PermissionId);
        builder.HasIndex(rp => new { rp.TenantId, rp.OrganisationRoleId, rp.PermissionId }).IsUnique();
        builder.HasIndex(rp => new { rp.TenantId, rp.PermissionId });
    }
}
