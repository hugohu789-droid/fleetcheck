using FleetCheck.Application.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// The audit columns every table has (SPEC 8: created_at, created_by, updated_at, updated_by) and the
/// row version used for optimistic concurrency. Mapped as shadow properties, so Domain entities do not
/// carry storage details.
/// </summary>
internal static class AuditColumns
{
    public const string CreatedAt = "CreatedAt";
    public const string CreatedBy = "CreatedBy";
    public const string UpdatedAt = "UpdatedAt";
    public const string UpdatedBy = "UpdatedBy";
    public const string RowVersion = "RowVersion";
}

/// <summary>
/// Fills the audit columns on save. Times are UTC (timestamptz, NFR-9a) from the injected
/// <see cref="TimeProvider"/>; the user is null when nobody is signed in (e.g. seeding).
/// </summary>
internal sealed class AuditColumnsInterceptor(TimeProvider timeProvider, ICurrentUser currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        // One timestamp for the whole save, so rows written together carry the same time.
        var now = timeProvider.GetUtcNow();
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Metadata.FindProperty(AuditColumns.CreatedAt) is null)
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(AuditColumns.CreatedAt).CurrentValue = now;
                    entry.Property(AuditColumns.CreatedBy).CurrentValue = userId;
                    entry.Property(AuditColumns.UpdatedAt).CurrentValue = now;
                    entry.Property(AuditColumns.UpdatedBy).CurrentValue = userId;
                    break;
                case EntityState.Modified:
                    entry.Property(AuditColumns.UpdatedAt).CurrentValue = now;
                    entry.Property(AuditColumns.UpdatedBy).CurrentValue = userId;
                    break;
            }
        }
    }
}
