using FleetCheck.Application.Common;
using FleetCheck.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Writes to tenant-owned tables (SPEC 7.1 rule 3, CLAUDE.md): a new row gets the current tenant's ID,
/// whatever the entity carried, and a changed or deleted row must belong to the current tenant.
/// </summary>
/// <remarks>
/// The query filter already hides other organisations' rows from reads, but an update does not read:
/// an entity built from another organisation's ID and attached as modified would be written by its key
/// alone. Checking the row's original tenant here stops that. It also stops a row being moved to
/// another organisation by changing its TenantId.
/// </remarks>
internal sealed class TenantOwnershipInterceptor(ICurrentTenant currentTenant) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Check(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Check(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Check(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
            var property = entry.Property(e => e.TenantId);

            if (entry.State == EntityState.Added)
            {
                // Set from the current tenant, never from input: anything the entity carried is replaced.
                property.CurrentValue = tenantId;
                continue;
            }

            if (property.OriginalValue != tenantId || property.CurrentValue != tenantId)
            {
                throw new InvalidOperationException(
                    $"{entry.Metadata.ClrType.Name} was not loaded for the current organisation, or its organisation was changed. "
                    + "Load tenant-owned records through the filtered context before changing them.");
            }
        }
    }
}
