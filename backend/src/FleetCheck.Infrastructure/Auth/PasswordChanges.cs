using FleetCheck.Application.Auth;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>
/// The account row and its refresh tokens for a password change (SPEC FR-A3), under row locks in one transaction.
/// A signed-in request: the tenant filter comes from the caller's access token, so no scope is opened, and the user
/// ID limits every query to the caller's own rows (as <see cref="RefreshTokens.RevokeOwnAsync"/>).
/// </summary>
/// <remarks>
/// Locks, not optimistic retries, so that once the current password is found right nothing another request does
/// can make the change fail and so tell the caller the guess was right without changing anything:
/// <list type="bullet">
/// <item>The account row is locked FOR UPDATE before the password is checked: another password change of the
/// account waits and then checks against the new hash; a sign-in waits and then fails, or finishes first and its
/// token is revoked here (<see cref="RefreshTokens.IssueForSignInAsync"/>).</item>
/// <item>No refresh token of the account can be inserted while the account row is locked: refresh_token and
/// platform_refresh_token have a foreign key to the account row, and inserting a row checks it with FOR KEY SHARE,
/// which waits for FOR UPDATE (FOR NO KEY UPDATE would not do). A sign-in or rotation that inserted a token before
/// the lock holds that KEY SHARE until it commits, so the lock waits for it, and the tokens read after it include
/// its token. So the tokens read below are all the account has until the commit.</item>
/// <item>Those tokens are locked FOR UPDATE before they are revoked: a rotation of one of them that loaded it
/// earlier waits and then fails on the row version (RefreshTokens.RotateAsync, Lost).</item>
/// </list>
/// The lock order is always the account row, then its tokens: a rotation takes the account row FOR KEY SHARE
/// before it updates the old token (RefreshTokens.RotateAsync), and sign-in takes only the account row before it
/// inserts. Logout, reuse revocation and the cleanup job update or delete tokens and insert none, so they never wait
/// on the account row. The security log rows that sign-in, logout and this change insert take no lock on it either:
/// the log has no foreign key to the account (docs/database.md, the user on a log row). Among token rows, this change and the cleanup job both lock in ID order. Logout, reuse
/// revocation and the revocation of a disabled account's tokens (RefreshTokens.RevokeUnrevokedAsync) update in no
/// fixed order, so a deadlock between one of them and this change over two token rows is not ruled out; PostgreSQL
/// then ends one of the two with an error.
/// </remarks>
internal sealed class PasswordChanges(FleetCheckDbContext db, ISecurityLog securityLog, TimeProvider time) : IPasswordChanges
{
    public async Task<IPasswordChange?> BeginAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // xmin is a system column, which * leaves out; the row version needs it.
            IUserAccount? account = tenantId is null
                ? await db.Set<PlatformUser>().FromSql($"SELECT *, xmin FROM platform_user WHERE id = {userId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken)
                : await db.Set<AppUser>().FromSql($"SELECT *, xmin FROM app_user WHERE id = {userId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
            if (account is null)
            {
                await transaction.DisposeAsync();
                return null;
            }

            return new Change(this, transaction, account, userId, tenantId);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private async Task CommitAsync(IDbContextTransaction transaction, Guid userId, Guid? tenantId, string? refreshToken, CancellationToken cancellationToken)
    {
        var tokens = await LockUnrevokedTokensAsync(userId, tenantId, cancellationToken);

        // The session kept is the family of the cookie sent, only when that cookie is one of this account's own
        // tokens and still live (SPEC FR-A3). The tokens read are this account's only; a cookie of anyone else,
        // revoked, expired, or no cookie at all keeps nothing.
        var keptHash = string.IsNullOrEmpty(refreshToken) ? null : RefreshTokens.Hash(refreshToken);
        var now = time.GetUtcNow();
        var kept = keptHash is null ? null : tokens.SingleOrDefault(t => t.TokenHash == keptHash && IsLive(t, now));
        foreach (var token in tokens.Where(t => kept is null || t.FamilyId != kept.FamilyId))
        {
            token.Revoke(now);
        }

        // The security log's row in the same transaction (SPEC FR-L2): no changed password without its row. Added
        // inside the signed-in account's own tenant (from its token), which ISecurityLog.Add checks.
        securityLog.Add(new SecurityEvent(SecurityEventType.PasswordChanged, Reason: null, userId, tenantId));

        // The new password hash, the revocations and the log row are saved and committed together, or not at all.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<List<RefreshTokenBase>> LockUnrevokedTokensAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken) =>
        tenantId is null
            ? [.. await db.Set<PlatformRefreshToken>()
                .FromSql($"SELECT *, xmin FROM platform_refresh_token WHERE platform_user_id = {userId} AND revoked_at IS NULL ORDER BY id FOR UPDATE")
                .ToListAsync(cancellationToken)]
            : [.. await db.Set<RefreshToken>()
                .FromSql($"SELECT *, xmin FROM refresh_token WHERE app_user_id = {userId} AND revoked_at IS NULL ORDER BY id FOR UPDATE")
                .ToListAsync(cancellationToken)];

    // Not revoked, not expired, and the family within its 30-day session (FR-A2). A token stored without its
    // family's start (written by the previous version during the deploy that added it) is not kept: the session
    // end cannot be told without the family, and signing it out is the safe side.
    private static bool IsLive(RefreshTokenBase token, DateTimeOffset now) =>
        token.IsUsableAt(now) && token.FamilyStartedAt is { } started && !RefreshTokenBase.SessionHasEnded(started, now);

    private sealed class Change(PasswordChanges owner, IDbContextTransaction transaction, IUserAccount account, Guid userId, Guid? tenantId)
        : IPasswordChange
    {
        public IUserAccount Account { get; } = account;

        public Task CommitAsync(string? refreshToken, CancellationToken cancellationToken) =>
            owner.CommitAsync(transaction, userId, tenantId, refreshToken, cancellationToken);

        // Rolls back if not committed, and releases the locks either way.
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
