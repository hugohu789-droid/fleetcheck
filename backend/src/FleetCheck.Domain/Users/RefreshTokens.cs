using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>
/// A refresh token (FR-A2): lets a client get a new access token without the password. Only a hash of
/// the token is stored; the token itself is sent once, in a cookie, and never kept.
/// </summary>
/// <remarks>
/// Each refresh replaces the token with a new one in the same family (rotation). A revoked token presented
/// again means it was copied, so the whole family is revoked (reuse detection). The times are passed in:
/// Domain never reads the clock.
/// </remarks>
public abstract class RefreshTokenBase : Entity
{
    /// <summary>How long a token lasts (FR-A2).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    protected RefreshTokenBase(Guid familyId, string tokenHash, DateTimeOffset issuedAt)
    {
        if (familyId == Guid.Empty)
        {
            throw new ArgumentException("A refresh token needs a family.", nameof(familyId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        FamilyId = familyId;
        TokenHash = tokenHash;
        ExpiresAt = issuedAt + Lifetime;
    }

    // For EF Core, which sets the stored values.
    protected RefreshTokenBase()
    {
        TokenHash = null!; // EF Core sets it from the non-null column right after construction.
    }

    /// <summary>Every token rotated from one sign-in shares its family.</summary>
    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Null while the token is usable; set once, when it is rotated, logged out or revoked.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>Not revoked and not yet expired at <paramref name="now"/>.</summary>
    public bool IsUsableAt(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Revokes the token. A token already revoked keeps its first revocation time.</summary>
    public void Revoke(DateTimeOffset at) => RevokedAt ??= at;
}

/// <summary>A refresh token of an organisation user (<c>refresh_token</c>).</summary>
public sealed class RefreshToken : RefreshTokenBase, ITenantOwned
{
    public RefreshToken(Guid appUserId, Guid familyId, string tokenHash, DateTimeOffset issuedAt)
        : base(familyId, tokenHash, issuedAt)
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
    public PlatformRefreshToken(Guid platformUserId, Guid familyId, string tokenHash, DateTimeOffset issuedAt)
        : base(familyId, tokenHash, issuedAt)
    {
        PlatformUserId = platformUserId;
    }

    // For EF Core, which sets the stored values.
    private PlatformRefreshToken()
    {
    }

    public Guid PlatformUserId { get; private set; }
}
