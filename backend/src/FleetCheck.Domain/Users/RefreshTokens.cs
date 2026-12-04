using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>
/// A refresh token (FR-A2): lets a client get a new access token without the password. Only a hash of
/// the token is stored; the token itself is sent once, in a cookie, and never kept.
/// </summary>
/// <remarks>
/// Each refresh replaces the token with a new one in the same family (rotation). A revoked token presented
/// again means it was copied, so the whole family is revoked (reuse detection). A family ends
/// <see cref="SessionLifetime"/> after the sign-in that started it, however often it is refreshed (SPEC
/// FR-A2, absolute session lifetime). No token this version issues has an expiry past that, so the ordinary
/// expiry check usually ends the session and the cookie expires with it. A token the previous version
/// wrote during the deploy that added the family start has a plain 7-day expiry, so rotation also checks
/// <see cref="SessionHasEnded"/>, and no token can be built once the session has ended. The times are
/// passed in: Domain never reads the clock.
/// </remarks>
public abstract class RefreshTokenBase : Entity
{
    /// <summary>How long a token lasts (FR-A2).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>How long a family lasts from its first sign-in, however often it is refreshed (FR-A2).</summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

    /// <summary>
    /// How long a dead token's row is kept after it expired or was revoked, whichever came first; then the
    /// daily cleanup deletes it (FR-A2). A revoked token presented again within that time still ends its
    /// family (reuse detection); after it, the family's session has ended anyway (a token is revoked at
    /// the earliest at its family's sign-in, and the session lasts <see cref="SessionLifetime"/>).
    /// </summary>
    public static readonly TimeSpan KeptAfterEnd = TimeSpan.FromDays(30);

    /// <param name="familyStartedAt">When the family's sign-in happened: <paramref name="issuedAt"/> for a sign-in, the family's start for a rotation.</param>
    protected RefreshTokenBase(Guid familyId, string tokenHash, DateTimeOffset issuedAt, DateTimeOffset familyStartedAt)
    {
        if (familyId == Guid.Empty)
        {
            throw new ArgumentException("A refresh token needs a family.", nameof(familyId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (familyStartedAt > issuedAt)
        {
            throw new ArgumentException("A token family cannot start after its token was issued.", nameof(familyStartedAt));
        }

        FamilyId = familyId;
        TokenHash = tokenHash;
        if (SessionHasEnded(familyStartedAt, issuedAt))
        {
            throw new ArgumentException("A token cannot be issued once its session has ended.", nameof(issuedAt));
        }

        FamilyStartedAt = familyStartedAt;

        // Seven days, but never past the end of the session: a token issued on day 25 expires on day 30.
        var sessionEnds = familyStartedAt + SessionLifetime;
        var lifetimeEnds = issuedAt + Lifetime;
        ExpiresAt = lifetimeEnds < sessionEnds ? lifetimeEnds : sessionEnds;
    }

    // For EF Core, which sets the stored values.
    protected RefreshTokenBase()
    {
        TokenHash = null!; // EF Core sets it from the non-null column right after construction.
    }

    /// <summary>Every token rotated from one sign-in shares its family.</summary>
    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; }

    /// <summary>
    /// When the family's sign-in happened. Null only on a token the previous version wrote while the deploy
    /// that added the column was running; rotation then takes the start from the rest of the family
    /// (Infrastructure, RefreshTokens).
    /// </summary>
    public DateTimeOffset? FamilyStartedAt { get; private set; }

    /// <summary>Issue time plus <see cref="Lifetime"/>, or the end of the session if that comes first.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Null while the token is usable; set once, when it is rotated, logged out or revoked.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>
    /// Whether a family that started at <paramref name="familyStartedAt"/> has ended at <paramref name="now"/>:
    /// at exactly <see cref="SessionLifetime"/> after the sign-in, as a token expires at exactly its expiry.
    /// </summary>
    public static bool SessionHasEnded(DateTimeOffset familyStartedAt, DateTimeOffset now) => now >= familyStartedAt + SessionLifetime;

    /// <summary>Not revoked and not yet expired at <paramref name="now"/>.</summary>
    public bool IsUsableAt(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Revokes the token. A token already revoked keeps its first revocation time.</summary>
    public void Revoke(DateTimeOffset at) => RevokedAt ??= at;
}

/// <summary>A refresh token of an organisation user (<c>refresh_token</c>).</summary>
public sealed class RefreshToken : RefreshTokenBase, ITenantOwned
{
    public RefreshToken(Guid appUserId, Guid familyId, string tokenHash, DateTimeOffset issuedAt, DateTimeOffset familyStartedAt)
        : base(familyId, tokenHash, issuedAt, familyStartedAt)
    {
        AppUserId = appUserId;
    }

    // For EF Core, which sets the stored values.
    private RefreshToken()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AppUserId { get; private set; }
}

/// <summary>A refresh token of a platform user, the Super Admin, who has no organisation (<c>platform_refresh_token</c>).</summary>
public sealed class PlatformRefreshToken : RefreshTokenBase
{
    public PlatformRefreshToken(Guid platformUserId, Guid familyId, string tokenHash, DateTimeOffset issuedAt, DateTimeOffset familyStartedAt)
        : base(familyId, tokenHash, issuedAt, familyStartedAt)
    {
        PlatformUserId = platformUserId;
    }

    // For EF Core, which sets the stored values.
    private PlatformRefreshToken()
    {
    }

    public Guid PlatformUserId { get; private set; }
}
