namespace FleetCheck.Application.Auth;

/// <summary>A new refresh token: the value goes to the client in the cookie and is never stored or logged.</summary>
public sealed record IssuedRefreshToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>What <see cref="IRefreshTokens.RotateAsync"/> did. The caller decides what each outcome means.</summary>
public abstract record RotationResult
{
    private RotationResult()
    {
    }

    /// <summary>The token was revoked and its successor issued.</summary>
    public sealed record Rotated(IssuedRefreshToken Token) : RotationResult;

    /// <summary>
    /// Nothing was rotated, because the stored token was revoked after it was found (another refresh with the
    /// same token won, or the family was revoked), expired in between, or is gone.
    /// </summary>
    public sealed record Lost : RotationResult;

    /// <summary>
    /// Nothing was rotated or revoked: the family's session ended (FR-A2, 30 days after its sign-in), though
    /// the token's own expiry has not passed. Only a token the previous version wrote can get here.
    /// </summary>
    public sealed record SessionEnded : RotationResult;
}

/// <summary>
/// A refresh token found by its hash, with only what refresh needs (SPEC 7.1 rule 2).
/// </summary>
/// <param name="TenantId">The user's organisation; null for a platform user.</param>
public sealed record RefreshTokenMatch(Guid TokenId, Guid UserId, Guid? TenantId, Guid FamilyId, DateTimeOffset ExpiresAt, bool IsRevoked);

/// <summary>Refresh tokens (FR-A2, FR-A3) of organisation and platform users. Implemented in Infrastructure.</summary>
public interface IRefreshTokens
{
    /// <summary>
    /// Starts a new family for a sign-in, only if the account's stored password hash is still
    /// <paramref name="verifiedPasswordHash"/>, the one the password was checked against; null if it changed. The
    /// check and the new token are one transaction holding a lock on the account row, so a password change (FR-A3)
    /// either finishes first and this sign-in fails, or waits and then revokes the new family.
    /// </summary>
    Task<IssuedRefreshToken?> IssueForSignInAsync(Guid userId, Guid? tenantId, string verifiedPasswordHash, CancellationToken cancellationToken);

    /// <summary>The token with this value in any organisation or among platform users, or null.</summary>
    Task<RefreshTokenMatch?> FindAsync(string value, CancellationToken cancellationToken);

    /// <summary>
    /// Revokes <paramref name="token"/> and issues its successor in the same family, unless the rotation
    /// cannot complete (<see cref="RotationResult.Lost"/>) or the family's session has ended
    /// (<see cref="RotationResult.SessionEnded"/>).
    /// </summary>
    Task<RotationResult> RotateAsync(RefreshTokenMatch token, CancellationToken cancellationToken);

    /// <summary>
    /// Revokes every token of the family (reuse detection), including a successor issued by a rotation running
    /// at the same time. The implementation retries a bounded number of times after such a race and throws if
    /// every try loses one.
    /// </summary>
    Task RevokeFamilyAsync(RefreshTokenMatch token, CancellationToken cancellationToken);

    /// <summary>Revokes every token of the user, in their organisation or among platform users.</summary>
    Task RevokeAllAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Revokes the token with this value if it belongs to this user (logout). A token of anyone else is
    /// left alone, so a signed-in user cannot end another user's session.
    /// </summary>
    Task RevokeOwnAsync(string value, Guid userId, Guid? tenantId, CancellationToken cancellationToken);
}
