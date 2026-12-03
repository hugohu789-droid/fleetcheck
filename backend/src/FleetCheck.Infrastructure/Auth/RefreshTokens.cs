using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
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
    TimeProvider time,
    ILogger<RefreshTokens> logger) : IRefreshTokens
{
    private const int _tokenBytes = 32;

    public Task<IssuedRefreshToken> IssueAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken) =>
        AddAsync(userId, tenantId, familyId: Guid.CreateVersion7(), cancellationToken);

    public Task<RefreshTokenMatch?> FindAsync(string value, CancellationToken cancellationToken) =>
        signInLookup.FindRefreshTokenByHashAsync(Hash(value), cancellationToken);

    public async Task<IssuedRefreshToken?> RotateAsync(RefreshTokenMatch token, CancellationToken cancellationToken)
    {
        using var _ = Scope(token.TenantId);
        RefreshTokenBase? stored = token.TenantId is null
            ? await db.Set<PlatformRefreshToken>().SingleOrDefaultAsync(t => t.Id == token.TokenId, cancellationToken)
            : await db.Set<RefreshToken>().SingleOrDefaultAsync(t => t.Id == token.TokenId, cancellationToken);
        var now = time.GetUtcNow();
        if (stored is null || !stored.IsUsableAt(now))
        {
            return null;
        }

        stored.Revoke(now);
        var (next, value) = New(token.UserId, token.TenantId, token.FamilyId, now);
        db.Add(next);

        // Two refreshes with the same token can both pass the RevokedAt check above if both load the row
        // before either saves. refresh_token and platform_refresh_token have the xmin row version
        // (FleetCheckDbContext, every entity), so the UPDATE that revokes the token matches only the xmin
        // that was loaded: the first save changes xmin, and the second matches no row and throws
        // DbUpdateConcurrencyException. That request gets null, and RefreshSession treats it as reuse and
        // revokes the family. Tested: WhenTwoRefreshesLoadTheTokenBeforeEitherSavesTheSecondSaveFails (the xmin
        // check itself), ARotationWhoseRowChangesBeforeItSavesReturnsNull (this catch, through RotateAsync)
        // and ARefreshThatLosesTheRotationRaceIsRefusedAndEndsTheFamily (RefreshSession's answer to null).
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            LogRotationRace(logger, token.TokenId);
            db.ChangeTracker.Clear();
            return null;
        }

        return new IssuedRefreshToken(value, next.ExpiresAt);
    }

    public async Task RevokeFamilyAsync(RefreshTokenMatch token, CancellationToken cancellationToken)
    {
        LogFamilyRevoked(logger, token.FamilyId, token.UserId);
        using var _ = Scope(token.TenantId);
        IEnumerable<RefreshTokenBase> family = token.TenantId is null
            ? await db.Set<PlatformRefreshToken>().Where(t => t.FamilyId == token.FamilyId && t.RevokedAt == null).ToListAsync(cancellationToken)
            : await db.Set<RefreshToken>().Where(t => t.FamilyId == token.FamilyId && t.RevokedAt == null).ToListAsync(cancellationToken);
        await RevokeAsync(family, cancellationToken);
    }

    public async Task RevokeAllAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        using var _ = Scope(tenantId);
        IEnumerable<RefreshTokenBase> tokens = tenantId is null
            ? await db.Set<PlatformRefreshToken>().Where(t => t.PlatformUserId == userId && t.RevokedAt == null).ToListAsync(cancellationToken)
            : await db.Set<RefreshToken>().Where(t => t.AppUserId == userId && t.RevokedAt == null).ToListAsync(cancellationToken);
        await RevokeAsync(tokens, cancellationToken);
    }

    public async Task RevokeOwnAsync(string value, Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var hash = Hash(value);

        // Logout is a signed-in request, so the tenant filter already limits refresh_token to the user's
        // organisation; the user ID limits it to the user's own tokens.
        RefreshTokenBase? token = tenantId is null
            ? await db.Set<PlatformRefreshToken>().SingleOrDefaultAsync(t => t.TokenHash == hash && t.PlatformUserId == userId, cancellationToken)
            : await db.Set<RefreshToken>().SingleOrDefaultAsync(t => t.TokenHash == hash && t.AppUserId == userId, cancellationToken);
        if (token is not null)
        {
            await RevokeAsync([token], cancellationToken);
        }
    }

    /// <summary>The stored form of a token: SHA-256 of its ASCII value, base64url.</summary>
    internal static string Hash(string value) => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    private async Task<IssuedRefreshToken> AddAsync(Guid userId, Guid? tenantId, Guid familyId, CancellationToken cancellationToken)
    {
        using var _ = Scope(tenantId);
        var (token, value) = New(userId, tenantId, familyId, time.GetUtcNow());
        db.Add(token);
        await db.SaveChangesAsync(cancellationToken);
        return new IssuedRefreshToken(value, token.ExpiresAt);
    }

    private async Task RevokeAsync(IEnumerable<RefreshTokenBase> tokens, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        foreach (var token in tokens)
        {
            token.Revoke(now);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static (RefreshTokenBase Token, string Value) New(Guid userId, Guid? tenantId, Guid familyId, DateTimeOffset now)
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(_tokenBytes));
        RefreshTokenBase token = tenantId is null
            ? new PlatformRefreshToken(userId, familyId, Hash(value), now)
            : new RefreshToken(userId, familyId, Hash(value), now);
        return (token, value);
    }

    // The token's own organisation: refresh is anonymous, so nothing else names one. A platform token
    // needs no scope.
    private static IDisposable? Scope(Guid? tenantId) => tenantId is null ? null : TenantScope.For(tenantId.Value);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token family {FamilyId} of user {UserId} revoked: a revoked token was used again")]
    private static partial void LogFamilyRevoked(ILogger logger, Guid familyId, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token {TokenId} was rotated by two requests at once; the later one is treated as reuse")]
    private static partial void LogRotationRace(ILogger logger, Guid tokenId);
}
