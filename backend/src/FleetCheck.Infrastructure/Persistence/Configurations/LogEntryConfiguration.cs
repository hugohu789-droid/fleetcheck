using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class LogEntryConfiguration : IEntityTypeConfiguration<LogEntry>
{
    public void Configure(EntityTypeBuilder<LogEntry> builder)
    {
        builder.ToTable("log_entry", t =>
        {
            t.HasCheckConstraint("ck_log_entry_type", EnumCheck.Sql<LogEntryType>("type"));
            t.HasCheckConstraint("ck_log_entry_status", EnumCheck.Sql<LogEntryStatus>("status"));
            t.HasCheckConstraint("ck_log_entry_payment_method", EnumCheck.Sql<PaymentMethod>("payment_method"));
            t.HasCheckConstraint("ck_log_entry_charging_place", EnumCheck.Sql<ChargingPlace>("charging_place"));
            t.HasCheckConstraint("ck_log_entry_compliance_record", "(type = 'Compliance') = (compliance_record_id IS NOT NULL)");
            t.HasCheckConstraint(
                "ck_log_entry_amount",
                "(amount IS NULL AND gst_amount IS NULL) OR (amount >= 0 AND (gst_amount IS NULL OR gst_amount BETWEEN 0 AND amount))");
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId);

        // Composite, so the database refuses an entry whose tenant_id is not its vehicle's or its record's (SPEC 7.1 rule 3).
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(e => new { e.TenantId, e.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });
        builder.HasOne<ComplianceRecord>().WithMany()
            .HasForeignKey(e => new { e.TenantId, e.ComplianceRecordId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id });

        builder.Property(e => e.Type).HasConversion<string>();
        builder.Property(e => e.Status).HasConversion<string>();
        builder.Property(e => e.PaymentMethod).HasConversion<string>();
        builder.Property(e => e.Currency).HasColumnType("char(3)").IsRequired();

        // Nullable: warranty work and notes have no amount, and not every receipt prints the GST.
        builder.Property(e => e.Amount).HasColumnType("numeric(12,2)");
        builder.Property(e => e.GstAmount).HasColumnType("numeric(12,2)");

        // Nullable: each belongs to some types only (LogEntryDetails.Check).
        builder.Property(e => e.ComplianceRecordId);
        builder.Property(e => e.Litres).HasColumnType("numeric(8,3)");
        builder.Property(e => e.IsFullTank);
        builder.Property(e => e.Kwh).HasColumnType("numeric(8,3)");
        builder.Property(e => e.ChargingPlace).HasConversion<string>();
        builder.Property(e => e.Description);
        builder.Property(e => e.NextServiceDate);
        builder.Property(e => e.NextServiceKm);
        builder.Property(e => e.Title);

        // Nullable: optional on every entry.
        builder.Property(e => e.Supplier);
        builder.Property(e => e.OdometerKm);
        builder.Property(e => e.Notes);

        // A vehicle's entries, latest last; also the index for the vehicle foreign key.
        builder.HasIndex(e => new { e.TenantId, e.VehicleId, e.Date });

        // The organisation's entries by date: the Costs and Maintenance pages.
        builder.HasIndex(e => new { e.TenantId, e.Date });

        // One cost, one entry; a removed one can be added again. The foreign key's own check cannot use an
        // index with a filter; it runs only when a record is deleted, which only the demo reseed does.
        builder.HasIndex(e => new { e.TenantId, e.ComplianceRecordId }).IsUnique().HasFilter("status = 'Active'");
    }
}
