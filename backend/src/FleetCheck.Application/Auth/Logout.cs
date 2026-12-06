using FleetCheck.Application.Common;
using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Auth;

/// <summary>Use case for <c>POST /api/auth/logout</c> (FR-A3): revokes the signed-in user's refresh token.</summary>
public sealed class Logout(IRefreshTokens refreshTokens, ICurrentUser currentUser, ICurrentTenant currentTenant, ISecurityLog securityLog)
{
    /// <param name="refreshToken">The value from the refresh cookie; null when there is no cookie, which needs nothing revoked.</param>
    public async Task ExecuteAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        // The endpoint requires a signed-in user, so both come from the access token. Only that user's own
        // token is revoked; a cookie holding someone else's token changes nothing.
        var userId = currentUser.UserId ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);
        var tenantId = currentTenant.TenantId;
        if (!string.IsNullOrEmpty(refreshToken))
        {
            await refreshTokens.RevokeOwnAsync(refreshToken, userId, tenantId, cancellationToken);
        }

        // Recorded with or without a cookie: the user signed out of this client either way (SPEC FR-L2). In the
        // signed-in user's own log, whatever cookie came with the request.
        await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.SignedOut, Reason: null, userId, tenantId));
    }
}
