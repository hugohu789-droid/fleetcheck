using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class DueItemConfiguration : IEntityTypeConfiguration<DueItem>
{
    public void Configure(EntityTypeBuilder<DueItem> builder)
    {
        builder.ToTable("due_item", t =>
        {
            t.HasCheckConstraint("ck_due_item_obligation_code", EnumCheck.Sql<ObligationCode>("obligation_code"));
            t.HasCheckConstraint("ck_due_item_status", EnumCheck.Sql<DueItemStatus>("status"));
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(d => d.TenantId);

        // Composite, so the database refuses a due item whose tenant_id is not its vehicle's (SPEC 7.1 rule 3).
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(d => new { d.TenantId, d.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });
        builder.Property(d => d.ObligationCode).HasConversion<string>();
        builder.Property(d => d.Status).HasConversion<string>();
        builder.Property(d => d.RuleCode).IsRequired();
        builder.Property(d => d.Reason).IsRequired();

        // Nullable: a due item has a date limit, a distance limit, or neither when data is missing (FR-C3a).
        builder.Property(d => d.DueDate);
        builder.Property(d => d.DueOdometerKm);

        // Nullable: set only for missing_data.
        builder.Property(d => d.MissingFact);

        // One item per vehicle and obligation; also the index for the vehicle foreign key.
        builder.HasIndex(d => new { d.TenantId, d.VehicleId, d.ObligationCode }).IsUnique();

        // The dashboard and the list's "next due" read items by status and date.
        builder.HasIndex(d => new { d.TenantId, d.Status, d.DueDate });
    }
}
