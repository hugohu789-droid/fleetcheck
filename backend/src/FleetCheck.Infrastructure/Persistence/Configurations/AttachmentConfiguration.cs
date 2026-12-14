using FleetCheck.Domain.Attachments;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachment", t =>
        {
            t.HasCheckConstraint("ck_attachment_type", EnumCheck.Sql<PictureType>("type"));
            t.HasCheckConstraint("ck_attachment_status", EnumCheck.Sql<AttachmentStatus>("status"));
            t.HasCheckConstraint("ck_attachment_size", "size > 0");
            t.HasCheckConstraint("ck_attachment_owner", "num_nonnulls(log_entry_id, compliance_record_id, vehicle_id) = 1");
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(a => a.TenantId);

        // Composite, so the database refuses a file whose tenant_id is not its entry's, record's or vehicle's (SPEC 7.1 rule 3).
        builder.HasOne<LogEntry>().WithMany()
            .HasForeignKey(a => new { a.TenantId, a.LogEntryId })
            .HasPrincipalKey(e => new { e.TenantId, e.Id });
        builder.HasOne<ComplianceRecord>().WithMany()
            .HasForeignKey(a => new { a.TenantId, a.ComplianceRecordId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id });
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(a => new { a.TenantId, a.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });

        // Nullable: a file belongs to one of the three.
        builder.Property(a => a.LogEntryId);
        builder.Property(a => a.ComplianceRecordId);
        builder.Property(a => a.VehicleId);

        builder.Property(a => a.FileName).IsRequired();
        builder.Property(a => a.Type).HasConversion<string>();
        builder.Property(a => a.Status).HasConversion<string>();

        builder.HasIndex(a => new { a.TenantId, a.LogEntryId });
        builder.HasIndex(a => new { a.TenantId, a.ComplianceRecordId });
        builder.HasIndex(a => new { a.TenantId, a.VehicleId });
    }
}
