using System.Data.Common;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>Deletes dead refresh token rows (FR-A2); see <see cref="IRefreshTokenCleanup"/>.</summary>
/// <remarks>
/// Rows are loaded and removed through the context, not with ExecuteDelete (banned, docs/backend.md), so
/// the tenant filter and TenantOwnershipInterceptor apply to every delete. Refresh tokens are credentials,
/// not business data, so they are deleted rather than archived (SPEC FR-A2). They are deleted in batches,
/// so a large backlog does not load every row at once.
/// </remarks>
internal sealed partial class RefreshTokenCleanup(
    FleetCheckDbContext db,
    TimeProvider time,
    ILogger<RefreshTokenCleanup> logger) : IRefreshTokenCleanup
{
    private const int _batchSize = 500;

    // Saves in a row that may lose to another writer before the step gives up (as RefreshTokens does for
    // revoking); the step's error is then logged and the run goes on. The next run tries again.
    private const int _raceAttempts = 10;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // A database error is logged here and the run goes on with the next step, so one organisation's
        // failure does not hold back the others, and the API, which does not need this job to serve requests,
        // keeps running when the database is down or not migrated yet (the API can start before the
        // migration bundle has run in a new environment). Rows left behind are deleted by the next run.
        // Any other exception is a defect and is not caught.
        if (string.IsNullOrWhiteSpace(db.Database.GetConnectionString()))
        {
            // The context is still created with no connection string (DependencyInjection), but every query
            // would throw; the health check reports the database as down.
            LogNoConnectionString(logger);
            return;
        }

        List<Guid> tenantIds;
        try
        {
            // The tenant table is not tenant-owned, so listing the organisations needs no scope; each one's
            // tokens are then deleted inside its own scope.
            tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            LogListFailed(logger, exception);
            return;
        }

        foreach (var tenantId in tenantIds)
        {
            using (TenantScope.For(tenantId))
            {
                try
                {
                    var deleted = await DeleteOrganisationTokensAsync(cancellationToken);
                    LogOrganisationCleaned(logger, tenantId, deleted);
                }
                catch (Exception exception) when (IsDatabaseError(exception))
                {
                    LogOrganisationFailed(logger, tenantId, exception);
                    db.ChangeTracker.Clear();
                }
            }
        }

        // The Super Admin's tokens belong to no organisation: no scope, and no tenant filter on the table.
        try
        {
            var platformDeleted = await DeleteAsync(db.Set<PlatformRefreshToken>(), cancellationToken);
            LogPlatformCleaned(logger, platformDeleted);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            LogPlatformFailed(logger, exception);
            db.ChangeTracker.Clear();
        }
    }

    // A database error, as opposed to a defect: what the database returned or a failed save, and a connection
    // failure, which Npgsql's execution strategy wraps in an InvalidOperationException around the
    // NpgsqlException ("likely due to a transient failure").
    private static bool IsDatabaseError(Exception exception) =>
        exception is DbException or DbUpdateException || exception is InvalidOperationException { InnerException: DbException };

    public Task<int> DeleteOrganisationTokensAsync(CancellationToken cancellationToken) =>

        // The tenant filter limits refresh_token to the scope's organisation, and throws with no scope.
        DeleteAsync(db.Set<RefreshToken>(), cancellationToken);

    private async Task<int> DeleteAsync<T>(DbSet<T> tokens, CancellationToken cancellationToken)
        where T : RefreshTokenBase
    {
        // A row is dead from its expiry or its revocation, whichever came first, and is kept KeptAfterEnd
        // after that. Deleted from exactly 30 days, as a token expires at exactly its expiry.
        var cutoff = time.GetUtcNow() - RefreshTokenBase.KeptAfterEnd;
        var deleted = 0;
        var racesInARow = 0;
        while (true)
        {
            var batch = await tokens
                .Where(t => t.ExpiresAt <= cutoff || t.RevokedAt <= cutoff)
                .OrderBy(t => t.Id)
                .Take(_batchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                return deleted;
            }

            tokens.RemoveRange(batch);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                deleted += batch.Count;
                racesInARow = 0;
            }
            catch (DbUpdateConcurrencyException) when (++racesInARow < _raceAttempts)
            {
                // Another replica's run, or a refresh, changed or deleted one of these rows since they were
                // loaded. Nothing in the batch was deleted; the next query loads what is still due.
                LogBatchRace(logger);
            }

            db.ChangeTracker.Clear();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Refresh token cleanup: {Deleted} rows deleted for organisation {TenantId}")]
    private static partial void LogOrganisationCleaned(ILogger logger, Guid tenantId, int deleted);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refresh token cleanup: {Deleted} platform rows deleted")]
    private static partial void LogPlatformCleaned(ILogger logger, int deleted);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refresh token cleanup: a batch changed while it was being deleted; loading again")]
    private static partial void LogBatchRace(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Refresh token cleanup: no connection string; nothing deleted this run")]
    private static partial void LogNoConnectionString(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Refresh token cleanup: could not list the organisations; nothing deleted this run")]
    private static partial void LogListFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Refresh token cleanup failed for organisation {TenantId}; the next run tries again")]
    private static partial void LogOrganisationFailed(ILogger logger, Guid tenantId, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Refresh token cleanup failed for the platform rows; the next run tries again")]
    private static partial void LogPlatformFailed(ILogger logger, Exception exception);
}
