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

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // The tenant table is not tenant-owned, so listing the organisations needs no scope; each one's
        // tokens are then deleted inside its own scope.
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenantIds)
        {
            using (TenantScope.For(tenantId))
            {
                var deleted = await DeleteOrganisationTokensAsync(cancellationToken);
                LogOrganisationCleaned(logger, tenantId, deleted);
            }
        }

        // The Super Admin's tokens belong to no organisation: no scope, and no tenant filter on the table.
        var platformDeleted = await DeleteAsync(db.Set<PlatformRefreshToken>(), cancellationToken);
        LogPlatformCleaned(logger, platformDeleted);
    }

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
            }
            catch (DbUpdateConcurrencyException)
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
}
