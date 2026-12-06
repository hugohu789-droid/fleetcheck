using FleetCheck.Domain.Logs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Log tables are insert-only (SPEC FR-L6, docs/database.md): a save that changes or deletes an
/// <see cref="ILogEntry"/> fails. The retention job (FR-L6, not built yet) will be the one exception.
/// </summary>
/// <remarks>
/// This sees every save. The one write it cannot see is SQL run through FromSql, which is allowed for locking
/// reads; an UPDATE that way is refused by the tables' trigger (migration AddSecurityLog). A DELETE that way is
/// left to review, because the retention job will need DELETE.
/// </remarks>
internal sealed class LogAppendOnlyInterceptor : SaveChangesInterceptor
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

    private static void Check(DbContext? context)
    {
        var changed = context?.ChangeTracker.Entries<ILogEntry>()
            .FirstOrDefault(e => e.State is EntityState.Modified or EntityState.Deleted);
        if (changed is not null)
        {
            throw new InvalidOperationException(
                $"{changed.Metadata.ClrType.Name} is a log row: rows are added, never changed or deleted (SPEC FR-L6).");
        }
    }
}
