using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class TodoConfiguration : IEntityTypeConfiguration<Todo>
{
    public void Configure(EntityTypeBuilder<Todo> builder)
    {
        builder.ToTable("todo", t =>
        {
            t.HasCheckConstraint("ck_todo_obligation_code", EnumCheck.Sql<ObligationCode>("obligation_code"));
            t.HasCheckConstraint("ck_todo_source", EnumCheck.Sql<TodoSource>("source"));
            t.HasCheckConstraint("ck_todo_source_obligation_code", "obligation_code IS NOT NULL OR source NOT IN ('DueItem', 'FailedInspection')");
            t.HasCheckConstraint("ck_todo_vehicle_or_driver", "CASE WHEN source = 'DriverLicence' THEN driver_id IS NOT NULL AND vehicle_id IS NULL ELSE vehicle_id IS NOT NULL AND driver_id IS NULL END");
            t.HasCheckConstraint("ck_todo_priority", EnumCheck.Sql<TodoPriority>("priority"));
            t.HasCheckConstraint("ck_todo_status", EnumCheck.Sql<TodoStatus>("status"));
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(t => t.TenantId);

        // Composite, so the database refuses a to-do whose tenant_id is not its vehicle's, its driver's or its closer's (SPEC 7.1
        // rule 3). completed_by is null while open and when the system closed it; the key is then not checked.
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(t => new { t.TenantId, t.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });
        builder.HasOne<Driver>().WithMany()
            .HasForeignKey(t => new { t.TenantId, t.DriverId })
            .HasPrincipalKey(d => new { d.TenantId, d.Id });
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(t => new { t.TenantId, t.CompletedBy })
            .HasPrincipalKey(u => new { u.TenantId, u.Id });

        // Nullable: a to-do is about a vehicle or a driver; the check above says which.
        builder.Property(t => t.VehicleId);
        builder.Property(t => t.DriverId);

        // Nullable: a service and a licence are no obligation.
        builder.Property(t => t.ObligationCode).HasConversion<string>();
        builder.Property(t => t.Source).HasConversion<string>();
        builder.Property(t => t.Priority).HasConversion<string>();
        builder.Property(t => t.Status).HasConversion<string>();
        builder.Property(t => t.Title).IsRequired();

        // Nullable: a to-do for a date limit has no end reading.
        builder.Property(t => t.DueOdometerKm);

        // Nullable: only a service to-do has one, and only when its entry gave a date.
        builder.Property(t => t.NextServiceDate);

        // Nullable: null while open.
        builder.Property(t => t.CompletedAt);

        // At most one open to-do per vehicle, obligation and source (TodoRules, FailedInspectionTodos); closed ones are kept. Also the index for the
        // vehicle foreign key's lookups of open to-dos.
        builder.HasIndex(t => new { t.TenantId, t.VehicleId, t.ObligationCode, t.Source })
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName("ux_todo_tenant_id_vehicle_id_obligation_code_source_open");

        // At most one open service to-do per vehicle (ServiceTodos). The index above does not see to it: in a unique index
        // two rows with no obligation count as different.
        builder.HasIndex(t => new { t.TenantId, t.VehicleId, t.Source })
            .IsUnique()
            .HasFilter("status = 'Open' AND source = 'Service'")
            .HasDatabaseName("ux_todo_tenant_id_vehicle_id_source_open_service");

        // At most one open licence to-do per driver (LicenceTodos).
        builder.HasIndex(t => new { t.TenantId, t.DriverId, t.Source })
            .IsUnique()
            .HasFilter("status = 'Open' AND source = 'DriverLicence'")
            .HasDatabaseName("ux_todo_tenant_id_driver_id_source_open_driver_licence");

        // The driver foreign key, and reading all of a driver's to-dos.
        builder.HasIndex(t => new { t.TenantId, t.DriverId });

        // The vehicle foreign key, and reading all of a vehicle's to-dos at recalculation.
        builder.HasIndex(t => new { t.TenantId, t.VehicleId });

        // The closer's foreign key.
        builder.HasIndex(t => new { t.TenantId, t.CompletedBy });

        // The list: by status, then due date.
        builder.HasIndex(t => new { t.TenantId, t.Status, t.DueDate });
    }
}
