using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("vehicle", t =>
        {
            t.HasCheckConstraint("ck_vehicle_operational_status", EnumCheck.Sql<OperationalStatus>("operational_status"));
            t.HasCheckConstraint("ck_vehicle_use", EnumCheck.Sql<VehicleUse>("use"));
            t.HasCheckConstraint("ck_vehicle_fuel_type", EnumCheck.Sql<FuelType>("fuel_type"));
            t.HasCheckConstraint(
                "ck_vehicle_jurisdiction_code",
                $"jurisdiction_code IN ({string.Join(", ", Jurisdictions.All.Select(j => $"'{j}'"))})");
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(v => v.TenantId);
        builder.Property(v => v.Plate).IsRequired();
        builder.Property(v => v.Make).IsRequired();
        builder.Property(v => v.Model).IsRequired();
        builder.Property(v => v.JurisdictionCode).IsRequired();

        // Nullable: not every vehicle's VIN is known (older and imported vehicles).
        builder.Property(v => v.Vin);

        // Nullable: a vehicle never registered in NZ, or whose dates are not known yet.
        builder.Property(v => v.FirstRegisteredNz);
        builder.Property(v => v.FirstRegisteredAnywhere);

        builder.Property(v => v.Use).HasConversion<string>();
        builder.Property(v => v.FuelType).HasConversion<string>();
        builder.Property(v => v.OperationalStatus).HasConversion<string>();

        // A plate is unique in the organisation (stored upper-case, so without regard to case); another
        // organisation may have the same plate. Also the index the list's plate order uses.
        builder.HasIndex(v => new { v.TenantId, v.Plate }).IsUnique();

        // (tenant_id, id) is the target of the records' and readings' foreign keys, so the database itself refuses
        // one whose tenant_id is not its vehicle's (SPEC 7.1 rule 3).
        builder.HasAlternateKey(v => new { v.TenantId, v.Id });
    }
}

internal sealed class ComplianceRecordConfiguration : IEntityTypeConfiguration<ComplianceRecord>
{
    public void Configure(EntityTypeBuilder<ComplianceRecord> builder)
    {
        builder.ToTable("compliance_record", t =>
        {
            t.HasCheckConstraint("ck_compliance_record_obligation_code", EnumCheck.Sql<ObligationCode>("obligation_code"));

            t.HasCheckConstraint("ck_compliance_record_result", EnumCheck.Sql<InspectionResult>("result"));

            // Only an inspection can fail, with its reason and without an expiry ("Vehicle log", task 1). Otherwise RUC is
            // limited by distance and the others by a printed expiry; never both (FR-C3a).
            t.HasCheckConstraint(
                "ck_compliance_record_limit",
                "(result = 'Failed' AND obligation_code IN ('Wof', 'Cof') AND expiry_date IS NULL AND end_odometer_km IS NULL AND failure_reason IS NOT NULL) OR "
                + "(result = 'Passed' AND failure_reason IS NULL AND obligation_code = 'Ruc' AND expiry_date IS NULL AND end_odometer_km IS NOT NULL) OR "
                + "(result = 'Passed' AND failure_reason IS NULL AND obligation_code <> 'Ruc' AND expiry_date IS NOT NULL AND end_odometer_km IS NULL AND expiry_date >= issued_on)");
        });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId);
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(r => new { r.TenantId, r.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });
        builder.Property(r => r.ObligationCode).HasConversion<string>();

        // The default is for the records there were before results, and for the previous version while this one deploys.
        builder.Property(r => r.Result).HasConversion<string>().HasDefaultValue(InspectionResult.Passed);

        // Nullable: only a failed inspection has a reason; the place and the reading are optional.
        builder.Property(r => r.FailureReason);
        builder.Property(r => r.PlaceName);
        builder.Property(r => r.PlaceAddress);
        builder.Property(r => r.OdometerKm);

        // Nullable: null for RUC, which ends at an odometer reading instead, and for a failed inspection.
        builder.Property(r => r.ExpiryDate);

        // Nullable: only RUC has an end reading.
        builder.Property(r => r.EndOdometerKm);

        // Nullable: optional on the record.
        builder.Property(r => r.CertificateNumber);
        builder.Property(r => r.Notes);

        // (tenant_id, id) is the target of a log entry's foreign key, as for a vehicle.
        builder.HasAlternateKey(r => new { r.TenantId, r.Id });

        // A vehicle's records by obligation, latest issue date last; also the index for the vehicle foreign key.
        builder.HasIndex(r => new { r.TenantId, r.VehicleId, r.ObligationCode, r.IssuedOn });
    }
}

internal sealed class OdometerReadingConfiguration : IEntityTypeConfiguration<OdometerReading>
{
    public void Configure(EntityTypeBuilder<OdometerReading> builder)
    {
        builder.ToTable("odometer_reading", t =>
            t.HasCheckConstraint("ck_odometer_reading_source", EnumCheck.Sql<OdometerSource>("source")));
        builder.HasOne<Tenant>().WithMany().HasForeignKey(r => r.TenantId);
        builder.HasOne<Vehicle>().WithMany()
            .HasForeignKey(r => new { r.TenantId, r.VehicleId })
            .HasPrincipalKey(v => new { v.TenantId, v.Id });
        builder.Property(r => r.Source).HasConversion<string>();

        // A vehicle's readings, latest last; also the index for the vehicle foreign key.
        builder.HasIndex(r => new { r.TenantId, r.VehicleId, r.RecordedAt });
    }
}
