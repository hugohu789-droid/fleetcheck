using FleetCheck.Application.Common;

namespace FleetCheck.Application.Auth;

/// <summary>Use case for <c>POST /api/auth/logout</c> (FR-A3): revokes the signed-in user's refresh token.</summary>
public sealed class Logout(IRefreshTokens refreshTokens, ICurrentUser currentUser, ICurrentTenant currentTenant)
{
    /// <param name="refreshToken">The value from the refresh cookie; null when there is no cookie, which needs nothing revoked.</param>
    public async Task ExecuteAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        // The endpoint requires a signed-in user, so both come from the access token. Only that user's own
        // token is revoked; a cookie holding someone else's token changes nothing.
        var userId = currentUser.UserId ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);
        await refreshTokens.RevokeOwnAsync(refreshToken, userId, currentTenant.TenantId, cancellationToken);
    }
}
