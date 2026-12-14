using System.Globalization;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Common;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>Which entities the audit log records (SPEC FR-L1): every entity except the ones listed here.</summary>
public static class AuditPolicy
{
    /// <summary>
    /// The exceptions, kept in this one place: the log tables themselves (the security log and the audit tables),
    /// refresh tokens, which are sessions the security log covers, and due items, which the engine calculates from
    /// the vehicle and its records (both audited) and the daily job rewrites as days pass, so nobody's change is lost.
    /// Architecture.Tests/Model pins this list and the audited one, so a new entity is on one of them on purpose.
    /// </summary>
    public static bool IsAudited(Type entityType) =>
        !typeof(ILogEntry).IsAssignableFrom(entityType)
        && !typeof(RefreshTokenBase).IsAssignableFrom(entityType)
        && entityType != typeof(DueItem);
}

/// <summary>
/// Writes the audit log (SPEC FR-L1): for every create, update and delete of an audited entity, one row saying
/// when, what, which entity and who, with a row per changed field holding its old and new values as text. An
/// organisation's entity goes to <c>audit_log</c>, anything else to <c>platform_audit_log</c>. The rows are added
/// to the same save, so they are written in the same transaction as the change, or not at all.
/// </summary>
/// <remarks>
/// <para>Registered first among the interceptors (DependencyInjection), so the rows it adds pass through the
/// others like any row: TenantOwnershipInterceptor sets their tenant again (to the same value) and
/// AuditColumnsInterceptor stamps their audit columns. The values it records are read before those run, which is
/// right only while they change nothing but fields the audit leaves out (tenant_id, the audit columns); an
/// interceptor added later that set a recorded field would not have that change recorded.</para>
/// <para>Old values are the change tracker's original values. They are the stored ones for an entity loaded from
/// the database, which CLAUDE.md requires before a change; an entity attached with Attach or Update would
/// carry the original values its caller supplied, so Architecture.Tests (AuditLogTests) refuses both.</para>
/// <para>A save can fail after the rows are added: a later interceptor refuses it (not reported to
/// SaveChangesFailed), the database refuses it, or it is canceled. The rows then stay Added in the tracker, and a
/// later save on the same context, perhaps in another organisation's scope, would write them. So every save
/// starts by detaching any audit rows still Added: only this interceptor adds them, so any found were built for
/// a save that did not happen. The failure hooks detach them too, as soon as EF Core reports the failure.</para>
/// </remarks>
internal sealed class AuditLogInterceptor(TimeProvider time, ICurrentUser currentUser, ICurrentTenant currentTenant) : SaveChangesInterceptor
{
    // The columns every row has, which the audit row itself stands for: its time and user, and the row version.
    private static readonly HashSet<string> _leftOut =
        [AuditColumns.CreatedAt, AuditColumns.CreatedBy, AuditColumns.UpdatedAt, AuditColumns.UpdatedBy, AuditColumns.RowVersion];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Write(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Write(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => DetachUnsaved(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        DetachUnsaved(eventData.Context);
        return Task.CompletedTask;
    }

    public override void SaveChangesCanceled(DbContextEventData eventData) => DetachUnsaved(eventData.Context);

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        DetachUnsaved(eventData.Context);
        return Task.CompletedTask;
    }

    private void Write(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        DetachUnsaved(context);
        context.ChangeTracker.DetectChanges();

        // Taken before any row is added, so the audit rows are not audited.
        var changes = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => AuditPolicy.IsAudited(e.Metadata.ClrType))
            .ToList();
        if (changes.Count == 0)
        {
            return;
        }

        // One time for the whole save, so its rows say they happened together.
        var now = time.GetUtcNow();
        var actedBy = currentUser.UserId;
        var actedByKind = actedBy is null ? null : currentUser.Kind;

        var rows = new List<object>();
        foreach (var entry in changes)
        {
            var row = BuildRow(context, entry, now, actedBy, actedByKind);
            if (row is not null)
            {
                rows.Add(row);
            }
        }

        context.AddRange(rows);
    }

    private object? BuildRow(DbContext context, EntityEntry entry, DateTimeOffset now, Guid? actedBy, ActorKind? actedByKind)
    {
        var action = entry.State switch
        {
            EntityState.Added => AuditAction.Created,
            EntityState.Deleted => AuditAction.Deleted,
            _ => AuditAction.Updated,
        };

        // GetTableName()!: every entity in this model is mapped to a table (no views, no owned-only types).
        var table = entry.Metadata.GetTableName()!;
        var store = StoreObjectIdentifier.Table(table, entry.Metadata.GetSchema());
        var fields = Fields(entry, action, store).ToList();
        if (action == AuditAction.Updated && fields.Count == 0)
        {
            // Nothing recorded changed (only the audit columns, say): no row.
            return null;
        }

        var entityId = (Guid)entry.Property(nameof(Entity.Id)).CurrentValue!; // Every entity has a Guid key, set when it is added.
        if (entry.Entity is ITenantOwned)
        {
            var tenantId = TenantOf(entry);
            var row = new AuditLogEntry(now, action, table, entityId, actedBy, actedByKind);
            foreach (var (field, oldValue, newValue, hidden) in fields)
            {
                row.AddField(field, oldValue, newValue, hidden);
            }

            // The row's organisation is the current tenant, set here before the row is tracked, so the field rows
            // take it from the row's key. TenantOwnershipInterceptor sets the same value again.
            context.Entry(row).Property(r => r.TenantId).CurrentValue = tenantId;
            foreach (var field in row.Fields)
            {
                context.Entry(field).Property(f => f.TenantId).CurrentValue = tenantId;
            }

            return row;
        }

        var platformRow = new PlatformAuditLogEntry(now, action, table, entityId, actedBy, actedByKind);
        foreach (var (field, oldValue, newValue, hidden) in fields)
        {
            platformRow.AddField(field, oldValue, newValue, hidden);
        }

        return platformRow;
    }

    // The current tenant, checked against the entity as TenantOwnershipInterceptor checks it: a changed or deleted
    // row must be the current tenant's, before and after. A defence in depth: that interceptor refuses the same
    // save, but this keeps an audit row from ever being built for another organisation's entity.
    private Guid TenantOf(EntityEntry entry)
    {
        var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
        if (entry.State != EntityState.Added)
        {
            var property = entry.Property(nameof(ITenantOwned.TenantId));
            if (!Equals(property.OriginalValue, tenantId) || !Equals(property.CurrentValue, tenantId))
            {
                throw new InvalidOperationException(
                    $"{entry.Metadata.ClrType.Name} was not loaded for the current organisation, or its organisation was changed. "
                    + "Load tenant-owned records through the filtered context before changing them.");
            }
        }

        return tenantId;
    }

    private static IEnumerable<(string Field, string? OldValue, string? NewValue, bool Hidden)> Fields(
        EntityEntry entry, AuditAction action, StoreObjectIdentifier store)
    {
        // A complex property (an organisation's contact and addresses) is columns of the entity's own table, so each of its
        // fields is recorded as any other.
        foreach (var values in entry.Properties.Concat(entry.ComplexProperties.SelectMany(c => c.Properties)))
        {
            var property = values.Metadata;
            if (property.IsPrimaryKey()
                || _leftOut.Contains(property.Name)
                || (entry.Entity is ITenantOwned && property.Name == nameof(ITenantOwned.TenantId)))
            {
                continue;
            }

            if (action == AuditAction.Updated && property.GetValueComparer().Equals(values.OriginalValue, values.CurrentValue))
            {
                continue;
            }

            // GetColumnName(store)!: every property here is mapped to a column of the entity's table.
            var column = property.GetColumnName(store)!;
            if (property.IsAuditHidden())
            {
                yield return (column, null, null, true);
                continue;
            }

            var oldValue = action == AuditAction.Created ? null : Text(property, values.OriginalValue);
            var newValue = action == AuditAction.Deleted ? null : Text(property, values.CurrentValue);
            yield return (column, oldValue, newValue, false);
        }
    }

    // The value as stored (after the property's converter, so an enum stored as text is its name), written in the
    // invariant culture: the log must read the same whatever the server's culture.
    private static string? Text(IProperty property, object? value)
    {
        if (value is null)
        {
            return null;
        }

        var stored = property.GetTypeMapping().Converter is { } converter ? converter.ConvertToProvider(value) : value;
        return stored switch
        {
            null => null,
            string text => text,
            bool flag => flag ? "true" : "false",
            Guid id => id.ToString("D"),
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset instant => instant.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => stored.ToString(),
        };
    }

    // Detaches every audit row still waiting to be inserted. Only this interceptor adds them, so at the start of a
    // save any found are left from one that did not complete, and after a failure they are that save's own.
    private static void DetachUnsaved(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var unsaved = context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added && e.Entity is AuditLogEntryBase or AuditLogFieldBase)
            .ToList();
        foreach (var entry in unsaved)
        {
            entry.State = EntityState.Detached;
        }
    }
}
