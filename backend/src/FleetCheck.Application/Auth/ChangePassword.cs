using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Auth;

/// <summary>
/// Use case for <c>POST /api/auth/change-password</c> (SPEC FR-A3): the signed-in account, organisation user or
/// Super Admin, changes its own password, and every other session of the account is signed out.
/// </summary>
/// <remarks>
/// The order of checks is SPEC FR-A3's: the rate limit (Api, ChangePasswordRateLimitFilter) and the request
/// checks (<see cref="ChangePasswordRequestValidator"/>) run before this; then the demo refusal; then the
/// current password, last. So a request that reaches the password check either fails on a wrong guess or
/// changes the password and signs out the other sessions: no answer confirms a right guess without that.
/// </remarks>
public sealed class ChangePassword(
    IPasswordChanges store,
    IPasswordVerifier passwords,
    IPasswordHashing hashing,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant)
{
    public const string CurrentPasswordIncorrect = "The current password is incorrect.";

    /// <param name="refreshToken">The value from the refresh cookie, null when there is none: the session kept signed in.</param>
    /// <exception cref="DemoAccountRestrictedException">A demo account (FR-A4): 403.</exception>
    /// <exception cref="FieldInvalidException">The current password is wrong: 400 naming the field.</exception>
    /// <exception cref="AuthenticationFailedException">The signed-in account no longer exists: 401.</exception>
    public async Task ExecuteAsync(ChangePasswordRequest request, string? refreshToken, CancellationToken cancellationToken)
    {
        // Both from the access token, never from the request.
        var userId = currentUser.UserId ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);
        var tenantId = currentTenant.TenantId;
        var account = await store.FindAsync(userId, tenantId, cancellationToken)
            ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);

        // Before the current password is checked, not only inside ChangePassword below: a demo account's
        // password is public, and its answer must not depend on the password sent.
        DemoAccountRules.EnsureMayChangePassword(account);

        if (!passwords.Verify(account.PasswordHash, request.CurrentPassword))
        {
            throw new FieldInvalidException(nameof(ChangePasswordRequest.CurrentPassword), CurrentPasswordIncorrect);
        }

        account.ChangePassword(hashing.Hash(request.NewPassword));
        await store.SaveAsync(account, userId, tenantId, refreshToken, cancellationToken);
    }
}
