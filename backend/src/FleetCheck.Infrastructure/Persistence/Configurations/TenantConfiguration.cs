using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    /// <summary>Gives each organisation the number in its readable code, <c>FC-0001</c> (FR-T1).</summary>
    public const string CodeSequence = "tenant_code_seq";

    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        // Table names are singular, as in SPEC 8.1 (tenant, app_user, ...).
        builder.ToTable("tenant", t =>
        {
            t.HasCheckConstraint("ck_tenant_status", EnumCheck.Sql<TenantStatus>("status"));
            t.HasCheckConstraint("ck_tenant_max_file_size_mb", $"max_file_size_mb BETWEEN 1 AND {Tenant.MaxFileSizeMbLimit}");
            t.HasCheckConstraint(
                "ck_tenant_jurisdiction_code",
                $"jurisdiction_code IN ({string.Join(", ", Jurisdictions.All.Select(j => $"'{j}'"))})");
        });

        // The trading name keeps the column it had before the organisation fields existed.
        builder.Property(t => t.Name).HasColumnName("name").IsRequired();

        // Existing organisations take the default when the column is added; both shared test organisations are in
        // Auckland (specs/compliance-engine.md, Demo v1).
        builder.Property(t => t.TimeZone).IsRequired().HasDefaultValue(Tenant.DefaultTimeZone);

        // Given by the database on insert, the existing rows included when the column is added (PostgreSQL works
        // out a volatile default for each row), so two organisations created at once never get the same code.
        // The sequence itself is declared in FleetCheckDbContext: only the model builder can declare one.
        builder.Property(t => t.Code)
            .IsRequired()
            .HasDefaultValueSql($"'FC-' || lpad(nextval('{CodeSequence}')::text, 4, '0')")
            .ValueGeneratedOnAdd();
        builder.HasIndex(t => t.Code).IsUnique();

        // The organisations created before the status existed are in use: the default gives them active. The sentinel
        // is a value no organisation has, so EF Core always writes the status it holds (trial included, the enum's
        // zero) instead of leaving it to the default.
        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasDefaultValue(TenantStatus.Active)
            .HasSentinel((TenantStatus)(-1));

        // The default is for the organisations already there, and for any the old version adds during the deploy.
        builder.Property(t => t.MaxFileSizeMb).HasDefaultValue(1).ValueGeneratedNever();

        // Nullable, all of the organisation's details below: the two shared test organisations were written before
        // these fields existed (the demo seeder fills them in at start). Every create and edit sets the required ones.
        builder.Property(t => t.LegalName);
        builder.Property(t => t.JurisdictionCode);
        builder.Property(t => t.Currency);
        builder.Property(t => t.BillingEmail);

        // Nullable: no reason given, or the status never changed.
        builder.Property(t => t.StatusReason);

        // Nullable: optional fields (FR-T1).
        builder.Property(t => t.Nzbn);
        builder.Property(t => t.GstNumber);
        builder.Property(t => t.InternalNotes);

        // Nullable as above, with the phone, an address's second line and region optional.
        builder.ComplexProperty(t => t.PrimaryContact, contact =>
        {
            contact.Property(c => c.Name).HasColumnName("primary_contact_name");
            contact.Property(c => c.Email).HasColumnName("primary_contact_email");
            contact.Property(c => c.Phone).HasColumnName("primary_contact_phone");
        });
        builder.ComplexProperty(t => t.PhysicalAddress, address => MapAddress(address, "physical"));

        // Nullable also when the postal address is the physical one.
        builder.ComplexProperty(t => t.PostalAddress, address => MapAddress(address, "postal"));
    }

    private static void MapAddress(ComplexPropertyBuilder<OrganisationAddress> address, string prefix)
    {
        address.Property(a => a.Line1).HasColumnName($"{prefix}_line1");
        address.Property(a => a.Line2).HasColumnName($"{prefix}_line2");
        address.Property(a => a.City).HasColumnName($"{prefix}_city");
        address.Property(a => a.Region).HasColumnName($"{prefix}_region");
        address.Property(a => a.Postcode).HasColumnName($"{prefix}_postcode");
        address.Property(a => a.Country).HasColumnName($"{prefix}_country");
    }
}
