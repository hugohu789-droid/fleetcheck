using FleetCheck.Application.Logs;
using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Auth;

/// <summary>Use case for <c>POST /api/auth/login</c>: email and password for an access token and a refresh token (FR-A1, FR-A2).</summary>
/// <remarks>
/// Every refusal is recorded in the security log (FR-L2) with its reason: in the account's organisation's
/// <c>security_log</c> when an account is found, otherwise in <c>platform_security_log</c>. Each refusal makes
/// exactly one insert, saved on its own, so the work done does not depend on the reason (FR-L2, no new signal).
/// The one difference left is the table: an organisation's row has a foreign key to its tenant, checked by an
/// index lookup, and a platform row has none, which is small beside the password hash every attempt computes.
/// The user is stored with no foreign key, so no user row is locked and a password change in progress on that
/// account does not delay the refusal. The success row is written by
/// <see cref="IRefreshTokens.IssueForSignInAsync"/>, in the same transaction as the new session.
/// </remarks>
public sealed class Login(IUserAccounts accounts, IPasswordVerifier passwords, IAccessTokenIssuer tokens, IRefreshTokens refreshTokens, ISecurityLog securityLog)
{
    /// <exception cref="AuthenticationFailedException">No such account, a wrong password, or a disabled account.</exception>
    /// <exception cref="OrganisationSuspendedException">The right password, but the organisation is suspended or cancelled.</exception>
    public async Task<AuthSession> ExecuteAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        // Stored emails are trimmed and lower case (UserFields.Email), and the unique indexes are on
        // lower(email), so the address matches however it is typed.
        var email = request.Email.Trim().ToLowerInvariant();
        var search = await accounts.FindForSignInAsync(email, cancellationToken);
        var account = search.Account;

        // The password is checked whether or not an account was found, and before the account's status,
        // so neither the response nor its timing tells whether the email exists or the account is disabled.
        // So a wrong password on a disabled account is recorded as a wrong password.
        var passwordMatches = passwords.Verify(account?.PasswordHash, request.Password);
        if (account is null)
        {
            throw await RefusedAsync(search.Ambiguous ? SecurityEventReason.AmbiguousEmail : SecurityEventReason.NoAccount, null);
        }

        if (!passwordMatches)
        {
            throw await RefusedAsync(SecurityEventReason.WrongPassword, account);
        }

        if (!account.IsActive)
        {
            throw await RefusedAsync(SecurityEventReason.InactiveAccount, account);
        }

        // Only with the right password, so the organisation's status is not told to someone without it (FR-A1).
        if (!await accounts.IsOrganisationOpenAsync(account.TenantId, cancellationToken))
        {
            await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.SignInRefused, SecurityEventReason.OrganisationInactive, account.UserId, account.TenantId));
            throw new OrganisationSuspendedException();
        }

        var grants = await accounts.GetGrantsAsync(account.UserId, account.TenantId, cancellationToken);
        var accessToken = tokens.Issue(account.UserId, account.TenantId, grants.Permissions);

        // Each sign-in starts a new refresh token family, so reuse detected in one session (one device)
        // does not end the others. Only while the password checked is still the stored one and the account is still
        // active: a password changed (FR-A3) or an account disabled since it was read fails the sign-in, with the
        // same 401 as every refusal and its own reason in the log (FR-L2).
        return await refreshTokens.IssueForSignInAsync(account.UserId, account.TenantId, account.PasswordHash, cancellationToken) switch
        {
            SignInIssue.Issued issued => new AuthSession(accessToken, issued.Token),
            SignInIssue.AccountInactive => throw await RefusedAsync(SecurityEventReason.InactiveAccount, account),
            SignInIssue.PasswordChanged => throw await RefusedAsync(SecurityEventReason.PasswordChangedDuringSignIn, account),
            var other => throw new InvalidOperationException($"Unknown sign-in result {other.GetType().Name}."),
        };
    }

    // Records the refusal and returns the one answer every refusal gets, for the caller to throw.
    private async Task<AuthenticationFailedException> RefusedAsync(SecurityEventReason reason, SignInAccount? account)
    {
        await securityLog.RecordAsync(new SecurityEvent(SecurityEventType.SignInRefused, reason, account?.UserId, account?.TenantId));
        return new AuthenticationFailedException(AuthenticationFailedException.SignInFailed);
    }
}
