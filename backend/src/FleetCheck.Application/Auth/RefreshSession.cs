using FleetCheck.Application.Common;

namespace FleetCheck.Application.Auth;

/// <summary>
/// Use case for <c>POST /api/auth/refresh</c> (FR-A2): a refresh token for a new access token and the
/// token's successor (rotation). Every refusal is the same 401, whatever the reason.
/// </summary>
public sealed class RefreshSession(
    IRefreshTokens refreshTokens,
    IUserAccounts accounts,
    IAccessTokenIssuer tokens,
    ICurrentUser currentUser,
    TimeProvider time)
{
    /// <param name="refreshToken">The value from the refresh cookie; null when there is no cookie.</param>
    /// <exception cref="AuthenticationFailedException">The token is missing, unknown, revoked or expired, belongs to someone other than a signed-in caller, its account is disabled, or its session has ended (FR-A2, 30 days after the sign-in).</exception>
    public async Task<AuthSession> ExecuteAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw Refused();
        }

        // Found in any organisation by its hash (SPEC 7.1 rule 2). The organisation used from here on is the
        // token's own, never anything in the request.
        var token = await refreshTokens.FindAsync(refreshToken, cancellationToken) ?? throw Refused();

        // A caller signed in as someone else is refused without touching the token: a refresh must not run
        // under another user's access token, and the token's owner keeps their session.
        if (currentUser.UserId is { } signedIn && signedIn != token.UserId)
        {
            throw Refused();
        }

        // A revoked token presented again was copied: whoever holds the newest token in the family may be
        // the thief or the user, so the whole family is revoked and both must sign in again.
        if (token.IsRevoked)
        {
            await refreshTokens.RevokeFamilyAsync(token, cancellationToken);
            throw Refused();
        }

        // Expired at ExpiresAt itself, the same rule as RefreshTokenBase.IsUsableAt, which RotateAsync checks
        // again on the stored row.
        if (time.GetUtcNow() >= token.ExpiresAt)
        {
            throw Refused();
        }

        // A disabled account loses every refresh token, not only this one (reviewer note on #26).
        var account = await accounts.FindAsync(token.UserId, token.TenantId, cancellationToken);
        // So does a user of a suspended or cancelled organisation (FR-A2).
        if (account is null || !account.IsActive || !await accounts.IsOrganisationOpenAsync(token.TenantId, cancellationToken))
        {
            await refreshTokens.RevokeAllAsync(token.UserId, token.TenantId, cancellationToken);
            throw Refused();
        }

        IssuedRefreshToken next;
        switch (await refreshTokens.RotateAsync(token, cancellationToken))
        {
            case RotationResult.Rotated rotated:
                next = rotated.Token;
                break;

            // The family's session has ended (FR-A2, 30 days after its sign-in). A token this version issues
            // already expires by then, so only a token the previous version wrote gets here. Refused like an
            // expired token: nothing is revoked, because nothing was copied.
            case RotationResult.SessionEnded:
                throw Refused();

            // The rotation could not complete: usually another refresh with the same token won the race, so
            // one of the two was a copy; the family is ended either way.
            case RotationResult.Lost:
                await refreshTokens.RevokeFamilyAsync(token, cancellationToken);
                throw Refused();

            // A new outcome must be handled here on purpose, not fall into one of the cases above.
            default:
                throw new InvalidOperationException("Unknown rotation result.");
        }

        // Permissions are read again, so role changes since sign-in reach the new access token.
        var grants = await accounts.GetGrantsAsync(token.UserId, token.TenantId, cancellationToken);
        return new AuthSession(tokens.Issue(token.UserId, token.TenantId, grants.Permissions), next);
    }

    private static AuthenticationFailedException Refused() => new(AuthenticationFailedException.SessionInvalid);
}
