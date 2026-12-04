namespace FleetCheck.Application.Auth;

/// <summary>A new refresh token: the value goes to the client in the cookie and is never stored or logged.</summary>
public sealed record IssuedRefreshToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>
/// A refresh token found by its hash, with only what refresh needs (SPEC 7.1 rule 2).
/// </summary>
/// <param name="TenantId">The user's organisation; null for a platform user.</param>
public sealed record RefreshTokenMatch(Guid TokenId, Guid UserId, Guid? TenantId, Guid FamilyId, DateTimeOffset ExpiresAt, bool IsRevoked);

/// <summary>Refresh tokens (FR-A2, FR-A3) of organisation and platform users. Implemented in Infrastructure.</summary>
public interface IRefreshTokens
{
    /// <summary>Starts a new family for a sign-in.</summary>
    Task<IssuedRefreshToken> IssueAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>The token with this value in any organisation or among platform users, or null.</summary>
    Task<RefreshTokenMatch?> FindAsync(string value, CancellationToken cancellationToken);

    /// <summary>
    /// Revokes <paramref name="token"/> and issues its successor in the same family. Null when the rotation
    /// cannot complete: the stored token was revoked after it was found (another refresh with the same token
    /// won, or the family was revoked), expired in between, or is gone. The caller treats null as reuse.
    /// </summary>
    /// <exception cref="AuthenticationFailedException">The family's session has ended (FR-A2, 30 days after its sign-in), though the token's own expiry has not passed: nothing is rotated or revoked.</exception>
    Task<IssuedRefreshToken?> RotateAsync(RefreshTokenMatch token, CancellationToken cancellationToken);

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
