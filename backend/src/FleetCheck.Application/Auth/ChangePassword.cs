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
/// current password, last. After a right password nothing is left that the caller can make fail: the account row
/// and the account's refresh tokens are locked (Infrastructure, PasswordChanges), so no other request can change
/// them before the commit, and the rest runs without the request's cancellation, so a caller who drops the
/// connection when no quick 400 comes back does not roll it back. A right guess is therefore answered only by
/// changing the password and signing out the other sessions. It can still end with a 500 on a database fault, or
/// on a deadlock over token rows with a logout or token revocation running at the same moment (see PasswordChanges).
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
        // The account row stays locked until the change is committed or disposed, so the password checked below
        // is the one replaced, and no sign-in with it can finish in between (Login, IRefreshTokens.IssueForSignInAsync).
        await using var change = await store.BeginAsync(userId, tenantId, cancellationToken)
            ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);
        var account = change.Account;

        // Before the current password is checked, not only inside ChangePassword below: a demo account's
        // password is public, and its answer must not depend on the password sent.
        DemoAccountRules.EnsureMayChangePassword(account);

        if (!passwords.Verify(account.PasswordHash, request.CurrentPassword))
        {
            throw new FieldInvalidException(nameof(ChangePasswordRequest.CurrentPassword), CurrentPasswordIncorrect);
        }

        // From here on, not cancelled with the request: a right guess takes longer to answer than a wrong one (one
        // more hash, then the save), so a caller could drop the connection when no 400 has come back and, if that
        // cancelled the save, learn the password was right with nothing changed (review round 3 on #52).
        account.ChangePassword(hashing.Hash(request.NewPassword));
        await change.CommitAsync(refreshToken, CancellationToken.None);
    }
}
