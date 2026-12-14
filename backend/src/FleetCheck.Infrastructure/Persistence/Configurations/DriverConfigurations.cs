using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class DriverConfiguration : IEntityTypeConfiguration<Driver>
{
    public void Configure(EntityTypeBuilder<Driver> builder)
    {
        builder.ToTable("driver", t => t.HasCheckConstraint("ck_driver_status", EnumCheck.Sql<DriverStatus>("status")));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(d => d.TenantId);
        builder.Property(d => d.Name).IsRequired();
        builder.Property(d => d.Status).HasConversion<string>();

        // Nullable: not every driver has given it.
        builder.Property(d => d.LicenceExpiresOn);

        // Nullable: many drivers never sign in. Composite: the user must be of the same organisation (SPEC 7.1 rule 3).
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(d => new { d.TenantId, d.UserId })
            .HasPrincipalKey(u => new { u.TenantId, u.Id });

        // A user is linked to at most one driver; PostgreSQL lets any number of drivers have none.
        builder.HasIndex(d => new { d.TenantId, d.UserId }).IsUnique();

        // The list's order.
        builder.HasIndex(d => new { d.TenantId, d.Name });

        // The target of the assignments' foreign key.
        builder.HasAlternateKey(d => new { d.TenantId, d.Id });
    }
}

internal sealed class VehicleAssignmentConfiguration : IEntityTypeConfiguration<VehicleAssignment>
{
    public void Configure(EntityTypeBuilder<VehicleAssignment> builder)
    {
        builder.ToTable("vehicle_assignment", t => t.HasCheckConstraint("ck_vehicle_assignment_dates", "end_date >= start_date"));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(a => a.TenantId);

        // Composite: the vehicle and the driver must be of the same organisation (SPEC 7.1 rule 3).
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(a => new { a.TenantId, a.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });
        builder.HasOne<Driver>().WithMany()
            .HasForeignKey(a => new { a.TenantId, a.DriverId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id });

        // Nullable: null while the assignment is current.
        builder.Property(a => a.EndDate);

        // One open assignment per vehicle and driver (FR-V4).
        builder.HasIndex(a => new { a.TenantId, a.VehicleId, a.DriverId }).IsUnique().HasFilter("end_date IS NULL");

        // A vehicle's history and a driver's; also the indexes for the two foreign keys.
        builder.HasIndex(a => new { a.TenantId, a.VehicleId, a.StartDate });
        builder.HasIndex(a => new { a.TenantId, a.DriverId, a.StartDate });
    }
}
