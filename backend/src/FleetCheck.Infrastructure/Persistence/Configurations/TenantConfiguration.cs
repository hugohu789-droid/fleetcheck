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
    }
}
