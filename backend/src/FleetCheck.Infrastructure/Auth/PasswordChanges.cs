using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>
/// The account row and its refresh tokens for a password change (SPEC FR-A3). A signed-in request: the tenant
/// filter comes from the caller's access token, so no scope is opened, and the user ID limits every query to the
/// caller's own rows (as <see cref="RefreshTokens.RevokeOwnAsync"/>).
/// </summary>
internal sealed partial class PasswordChanges(FleetCheckDbContext db, TimeProvider time, ILogger<PasswordChanges> logger)
    : IPasswordChanges
{
    // How many times the save is tried again after a refresh of one of the account's other sessions changed a
    // token row between the load and the save (the same bound as RefreshTokens' revocation).
    private const int _saveAttempts = 10;

    public async Task<IUserAccount?> FindAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken) =>
        tenantId is null
            ? await db.Set<PlatformUser>().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            : await db.Set<AppUser>().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public async Task SaveAsync(IUserAccount account, Guid userId, Guid? tenantId, string? refreshToken, CancellationToken cancellationToken)
    {
        if (db.Entry(account).State == EntityState.Detached)
        {
            throw new InvalidOperationException("Save only an account loaded by FindAsync in this scope.");
        }

        var keptHash = string.IsNullOrEmpty(refreshToken) ? null : RefreshTokens.Hash(refreshToken);
        for (var attempt = 1; ; attempt++)
        {
            var tokens = tenantId is null
                ? [.. await db.Set<PlatformRefreshToken>().Where(t => t.PlatformUserId == userId && t.RevokedAt == null).ToListAsync(cancellationToken)]
                : (List<RefreshTokenBase>)[.. await db.Set<RefreshToken>().Where(t => t.AppUserId == userId && t.RevokedAt == null).ToListAsync(cancellationToken)];

            // The session kept is the family of the cookie sent, only when that cookie is one of this account's
            // own tokens and still live (SPEC FR-A3). The query above already limits it to this account; a
            // cookie of anyone else, revoked, expired or with no cookie at all keeps nothing.
            var now = time.GetUtcNow();
            var kept = keptHash is null ? null : tokens.SingleOrDefault(t => t.TokenHash == keptHash && IsLive(t, now));
            foreach (var token in tokens.Where(t => kept is null || t.FamilyId != kept.FamilyId))
            {
                token.Revoke(now);
            }

            // One SaveChanges, so one transaction: the new password hash and the revocations are saved together
            // or not at all.
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException conflict) when (conflict.Entries.Any(e => e.Entity is IUserAccount))
            {
                // The account row changed since it was loaded: only another password change of the same account
                // does that today, and it succeeded, so this one is refused rather than overwriting it.
                throw new ConcurrencyConflictException("The account was changed by another request. Try again.");
            }
            catch (DbUpdateConcurrencyException) when (attempt < _saveAttempts)
            {
                // A refresh of another session rotated one of the tokens between the load and the save, and so
                // issued a successor the load did not see. Nothing was saved; the tokens are loaded again, which
                // finds the successor, and the save is tried again. The account's change stays tracked.
                LogTokenRace(logger, attempt);
                foreach (var entry in db.ChangeTracker.Entries<RefreshTokenBase>().ToList())
                {
                    entry.State = EntityState.Detached;
                }
            }
        }
    }

    // Not revoked, not expired, and the family within its 30-day session (FR-A2). A token stored without its
    // family's start (written by the previous version during the deploy that added it) is not kept: the session
    // end cannot be told without the family, and signing it out is the safe side.
    private static bool IsLive(RefreshTokenBase token, DateTimeOffset now) =>
        token.IsUsableAt(now) && token.FamilyStartedAt is { } started && !RefreshTokenBase.SessionHasEnded(started, now);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password change attempt {Attempt} lost a race with a refresh token rotation; trying again")]
    private static partial void LogTokenRace(ILogger logger, int attempt);
}
