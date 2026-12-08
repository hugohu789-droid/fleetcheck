using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>
/// Refresh tokens in <c>refresh_token</c> (organisation users) and <c>platform_refresh_token</c> (Super
/// Admin). A token is 32 random bytes, base64url; only its SHA-256 hash is stored, so a copy of the table
/// cannot be used to refresh. A plain hash is enough: the value is random, not a password, so it cannot
/// be guessed from the hash.
/// </summary>
/// <remarks>
/// Only <see cref="FindAsync"/> searches every organisation, through <see cref="SignInLookup"/>. Issuing,
/// rotating and revoking for refresh (anonymous requests) run inside <see cref="TenantScope"/> for the
/// token's own organisation, with the tenant filter on (SPEC 7.1 rule 2). Logout
/// (<see cref="RevokeOwnAsync"/>) is a signed-in request and opens no scope: the tenant filter comes from
/// the caller's access token, and the user ID limits it to the caller's own tokens.
/// </remarks>
internal sealed partial class RefreshTokens(
    FleetCheckDbContext db,
    SignInLookup signInLookup,
    ISecurityLog securityLog,
    TimeProvider time,
    ILogger<RefreshTokens> logger) : IRefreshTokens
{
    private const int _tokenBytes = 32;

    // How many times a revocation is tried again after a concurrent rotation changed one of its rows. Each
    // retry needs another rotation to commit inside the few milliseconds between the load and the save.
    private const int _revokeAttempts = 10;

    public async Task<SignInIssue> IssueForSignInAsync(Guid userId, Guid? tenantId, string verifiedPasswordHash, CancellationToken cancellationToken)
    {
        using var _ = Scope(tenantId);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // FOR SHARE on the account row while its hash is the one verified and it is active: a password change holds
        // FOR UPDATE on that row from before it checks the current password until it commits (PasswordChanges), and
        // so does the old Super Admin's retirement (DemoSuperAdminRetirement) while it disables the account. If one
        // of them holds it, this waits, then reads the committed row, finds the new hash or the Disabled status, and
        // the sign-in fails. If this holds it, they wait until the new token is committed, and then revoke it with the
        // others. The row is read without filtering on hash or status, so Login can record which check failed
        // (FR-L2); a missing row or a changed hash is checked first, then the status.
        // (xmin is a system column, which * leaves out; the row version needs it.)
        var rows = tenantId is null
            ? await db.Set<PlatformUser>()
                .FromSql($"SELECT *, xmin FROM platform_user WHERE id = {userId} FOR SHARE")
                .Select(u => new { u.PasswordHash, u.Status }).ToListAsync(cancellationToken)
            : await db.Set<AppUser>()
                .FromSql($"SELECT *, xmin FROM app_user WHERE id = {userId} FOR SHARE")
                .Select(u => new { u.PasswordHash, u.Status }).ToListAsync(cancellationToken);
        if (rows is not [var row] || !string.Equals(row.PasswordHash, verifiedPasswordHash, StringComparison.Ordinal))
        {
            return new SignInIssue.PasswordChanged();
        }

        if (row.Status != UserStatus.Active)
        {
            return new SignInIssue.AccountInactive();
        }

        // The sign-in's row in the security log (FR-L2), saved with the new token in this transaction: no session
        // without its row. Added only after the check above, so a sign-in refused there leaves nothing tracked and
        // Login can record its refusal on its own. Nothing below clears the change tracker before the save.
        securityLog.Add(new SecurityEvent(SecurityEventType.SignInSucceeded, Reason: null, userId, tenantId));
        var issued = await AddAsync(userId, tenantId, familyId: Guid.CreateVersion7(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SignInIssue.Issued(issued);
    }

    public Task<RefreshTokenMatch?> FindAsync(string value, CancellationToken cancellationToken) =>
        signInLookup.FindRefreshTokenByHashAsync(Hash(value), cancellationToken);

    public async Task<RotationResult> RotateAsync(RefreshTokenMatch token, CancellationToken cancellationToken)
    {
        using var _ = Scope(token.TenantId);

        // The account row first, FOR KEY SHARE, as the successor's foreign key check would take it anyway, but
        // before the old token's row: every path that writes an account's tokens takes the account row before
        // the token rows (a password change, PasswordChanges, takes it FOR UPDATE), so none waits on another in a
        // cycle. Taken later, by the INSERT after the UPDATE, a rotation holding the old token's row would wait
        // on a change holding the account row and waiting on that token: a deadlock.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var accountLocked = token.TenantId is null
            ? await db.Set<PlatformUser>().FromSql($"SELECT *, xmin FROM platform_user WHERE id = {token.UserId} FOR KEY SHARE").Select(u => u.Id).ToListAsync(cancellationToken)
            : await db.Set<AppUser>().FromSql($"SELECT *, xmin FROM app_user WHERE id = {token.UserId} FOR KEY SHARE").Select(u => u.Id).ToListAsync(cancellationToken);
        // The account was deleted: its tokens went with it (foreign key), so there is nothing to rotate.
        if (accountLocked.Count == 0)
        {
            return new RotationResult.Lost();
        }

        RefreshTokenBase? stored = token.TenantId is null
            ? await db.Set<PlatformRefreshToken>().SingleOrDefaultAsync(t => t.Id == token.TokenId, cancellationToken)
            : await db.Set<RefreshToken>().SingleOrDefaultAsync(t => t.Id == token.TokenId, cancellationToken);
        var now = time.GetUtcNow();
        // The row is gone, was revoked after RefreshSession found it, or expired in between.
        if (stored is null || !stored.IsUsableAt(now))
        {
            return new RotationResult.Lost();
        }

        // The successor keeps the family's start, so the session still ends 30 days after its sign-in. Not
        // later than now: with more than one replica, a clock a few milliseconds behind the one that issued
        // the token must not make the start look like it is in the future.
        var familyStart = stored.FamilyStartedAt ?? await FamilyStartFromSiblingsAsync(token, cancellationToken);
        familyStart = familyStart < now ? familyStart : now;

        // A token the previous version wrote has a plain 7-day expiry, which can pass the session end, so
        // its own expiry does not stop it. Nothing is rotated or revoked; RefreshSession refuses it.
        if (RefreshTokenBase.SessionHasEnded(familyStart, now))
        {
            return new RotationResult.SessionEnded();
        }

        stored.Revoke(now);
        var (next, value) = New(token.UserId, token.TenantId, token.FamilyId, now, familyStart);
        db.Add(next);

        // Two refreshes with the same token can both pass the RevokedAt check above if both load the row
        // before either saves. refresh_token and platform_refresh_token have the xmin row version
        // (FleetCheckDbContext, every entity), so the UPDATE that revokes the token matches only the xmin
        // that was loaded: the first save changes xmin, and the second matches no row and throws
        // DbUpdateConcurrencyException. That request gets Lost, and RefreshSession treats it as reuse and
        // revokes the family. Tested: WhenTwoRefreshesLoadTheTokenBeforeEitherSavesTheSecondSaveFails (the xmin
        // check itself), ARotationWhoseRowChangesBeforeItSavesIsLost (this catch, through RotateAsync)
        // and ARefreshThatLosesTheRotationRaceIsRefusedAndEndsTheFamily (RefreshSession's answer to Lost).
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            LogRotationRace(logger, token.TokenId);
            db.ChangeTracker.Clear();
            return new RotationResult.Lost();
        }

        await transaction.CommitAsync(cancellationToken);
        return new RotationResult.Rotated(new IssuedRefreshToken(value, next.ExpiresAt));
    }

    /// <summary>
    /// The family's start for a token stored without one: written by the previous version while the deploy
    /// that added family_started_at was running (the column is nullable for that; docs/database.md, expand
    /// first). That token may itself be a rotation, so its own issue time is not the family's sign-in. The
    /// family's earliest stored start is (the migration filled it for every token before the deploy), or
    /// failing that the family's first token's creation time, the same rule as the migration.
    /// </summary>
    private async Task<DateTimeOffset> FamilyStartFromSiblingsAsync(RefreshTokenMatch token, CancellationToken cancellationToken)
    {
        if (token.TenantId is null)
        {
            var family = db.Set<PlatformRefreshToken>().Where(t => t.FamilyId == token.FamilyId);
            return await family.MinAsync(t => t.FamilyStartedAt, cancellationToken)
                ?? await family.MinAsync(t => EF.Property<DateTimeOffset>(t, AuditColumns.CreatedAt), cancellationToken);
        }
        else
        {
            var family = db.Set<RefreshToken>().Where(t => t.FamilyId == token.FamilyId);
            return await family.MinAsync(t => t.FamilyStartedAt, cancellationToken)
                ?? await family.MinAsync(t => EF.Property<DateTimeOffset>(t, AuditColumns.CreatedAt), cancellationToken);
        }
    }

    public async Task RevokeFamilyAsync(RefreshTokenMatch token, CancellationToken cancellationToken)
    {
        LogFamilyRevoked(logger, token.FamilyId, token.UserId);
        using var _ = Scope(token.TenantId);
        // Two calls, not a conditional: the two tables are different entity types.
        if (token.TenantId is null)
        {
            await RevokeUnrevokedAsync(db.Set<PlatformRefreshToken>().Where(t => t.FamilyId == token.FamilyId && t.RevokedAt == null), cancellationToken);
        }
        else
        {
            await RevokeUnrevokedAsync(db.Set<RefreshToken>().Where(t => t.FamilyId == token.FamilyId && t.RevokedAt == null), cancellationToken);
        }
    }

    public async Task RevokeAllAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        using var _ = Scope(tenantId);
        if (tenantId is null)
        {
            await RevokeUnrevokedAsync(db.Set<PlatformRefreshToken>().Where(t => t.PlatformUserId == userId && t.RevokedAt == null), cancellationToken);
        }
        else
        {
            await RevokeUnrevokedAsync(db.Set<RefreshToken>().Where(t => t.AppUserId == userId && t.RevokedAt == null), cancellationToken);
        }
    }

    public async Task RevokeOwnAsync(string value, Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var hash = Hash(value);

        // Logout is a signed-in request, so the tenant filter already limits refresh_token to the user's
        // organisation; the user ID limits it to the user's own tokens.
        if (tenantId is null)
        {
            await RevokeUnrevokedAsync(db.Set<PlatformRefreshToken>().Where(t => t.TokenHash == hash && t.PlatformUserId == userId && t.RevokedAt == null), cancellationToken);
        }
        else
        {
            await RevokeUnrevokedAsync(db.Set<RefreshToken>().Where(t => t.TokenHash == hash && t.AppUserId == userId && t.RevokedAt == null), cancellationToken);
        }
    }

    /// <summary>The stored form of a token: SHA-256 of its ASCII value, base64url.</summary>
    internal static string Hash(string value) => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    private async Task<IssuedRefreshToken> AddAsync(Guid userId, Guid? tenantId, Guid familyId, CancellationToken cancellationToken)
    {
        using var _ = Scope(tenantId);
        // A sign-in starts the family now.
        var now = time.GetUtcNow();
        var (token, value) = New(userId, tenantId, familyId, now, familyStartedAt: now);
        db.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        return new IssuedRefreshToken(value, token.ExpiresAt);
    }

    /// <summary>
    /// Revokes every token the query finds, even while the same tokens are being rotated: up to
    /// <see cref="_revokeAttempts"/> tries. If every try loses a race, the DbUpdateConcurrencyException is
    /// thrown (a 500) and nothing from the last try is revoked.
    /// </summary>
    /// <remarks>
    /// The rows are loaded with their xmin, so a rotation that commits between the load and the save makes the
    /// save fail (DbUpdateConcurrencyException) and nothing is revoked. That rotation also issued a successor
    /// the first load did not see. So the query is run again, which finds the successor, and the save is tried
    /// again. Once a save succeeds, every row it revoked has a new xmin, so a rotation of any of them that
    /// loaded earlier fails in RotateAsync, and no new successor can appear. Without the retry, a thief
    /// rotating the stolen family in a loop could make reuse detection fail with a 500 and keep the session.
    /// Tested: AReuseThatRacesARotationStillRevokesTheWholeFamily.
    /// </remarks>
    private async Task RevokeUnrevokedAsync<T>(IQueryable<T> query, CancellationToken cancellationToken)
        where T : RefreshTokenBase
    {
        for (var attempt = 1; ; attempt++)
        {
            var tokens = await query.ToListAsync(cancellationToken);
            if (tokens.Count == 0)
            {
                return;
            }

            var now = time.GetUtcNow();
            foreach (var token in tokens)
            {
                token.Revoke(now);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < _revokeAttempts)
            {
                LogRevokeRace(logger, attempt);
                db.ChangeTracker.Clear();
            }
        }
    }

    private static (RefreshTokenBase Token, string Value) New(Guid userId, Guid? tenantId, Guid familyId, DateTimeOffset now, DateTimeOffset familyStartedAt)
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(_tokenBytes));
        RefreshTokenBase token = tenantId is null
            ? new PlatformRefreshToken(userId, familyId, Hash(value), now, familyStartedAt)
            : new RefreshToken(userId, familyId, Hash(value), now, familyStartedAt);
        return (token, value);
    }

    // The token's own organisation: refresh is anonymous, so nothing else names one. A platform token
    // needs no scope.
    private static IDisposable? Scope(Guid? tenantId) => tenantId is null ? null : TenantScope.For(tenantId.Value);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token family {FamilyId} of user {UserId} revoked: a revoked token was used again, or a rotation could not complete")]
    private static partial void LogFamilyRevoked(ILogger logger, Guid familyId, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token {TokenId} was rotated by two requests at once; the later one is treated as reuse")]
    private static partial void LogRotationRace(ILogger logger, Guid tokenId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token revocation attempt {Attempt} lost a race with a rotation; trying again")]
    private static partial void LogRevokeRace(ILogger logger, int attempt);
}
