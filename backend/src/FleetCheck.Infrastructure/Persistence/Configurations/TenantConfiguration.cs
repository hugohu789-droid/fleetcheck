using FleetCheck.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetCheck.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        // Table names are singular, as in SPEC 8.1 (tenant, app_user, ...).
        builder.ToTable("tenant");
        builder.Property(t => t.Name).IsRequired();

        // Existing organisations take the default when the column is added; both shared test organisations are in
        // Auckland (specs/compliance-engine.md, Demo v1).
        builder.Property(t => t.TimeZone).IsRequired().HasDefaultValue(Tenant.DefaultTimeZone);
    }
}
