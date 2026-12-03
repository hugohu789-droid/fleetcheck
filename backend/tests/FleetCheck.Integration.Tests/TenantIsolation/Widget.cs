using FleetCheck.Domain.Common;
using FleetCheck.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// A tenant-owned entity that exists only in these tests. The real tenant-owned tables come with
/// later tasks; this one lets the isolation machinery be tested now, through the app's own
/// FleetCheckDbContext, conventions and interceptors.
/// </summary>
internal sealed class Widget : Entity, ITenantOwned
{
    public Widget(string name) => Name = name;

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    public void Rename(string name) => Name = name;
}

/// <summary>Adds <see cref="Widget"/> to the app's model before the app's own configuration runs.</summary>
internal sealed class WidgetModelCustomizer(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        modelBuilder.Entity<Widget>(widget =>
        {
            widget.ToTable("test_widget");
            widget.HasOne<Tenant>().WithMany().HasForeignKey(w => w.TenantId);
        });

        // Runs FleetCheckDbContext.OnModelCreating, which applies the conventions to Widget too.
        base.Customize(modelBuilder, context);
    }
}
