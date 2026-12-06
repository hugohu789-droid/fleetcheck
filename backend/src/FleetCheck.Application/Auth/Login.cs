namespace FleetCheck.Application.Auth;

/// <summary>Use case for <c>POST /api/auth/login</c>: email and password for an access token and a refresh token (FR-A1, FR-A2).</summary>
public sealed class Login(IUserAccounts accounts, IPasswordVerifier passwords, IAccessTokenIssuer tokens, IRefreshTokens refreshTokens)
{
    /// <exception cref="AuthenticationFailedException">No such account, a wrong password, or a disabled account.</exception>
    public async Task<AuthSession> ExecuteAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        // Stored emails are trimmed and lower case (UserFields.Email), and the unique indexes are on
        // lower(email), so the address matches however it is typed.
        var email = request.Email.Trim().ToLowerInvariant();
        var account = await accounts.FindForSignInAsync(email, cancellationToken);

        // The password is checked whether or not an account was found, and before the account's status,
        // so neither the response nor its timing tells whether the email exists or the account is disabled.
        var passwordMatches = passwords.Verify(account?.PasswordHash, request.Password);
        if (account is null || !passwordMatches || !account.IsActive)
        {
            throw new AuthenticationFailedException(AuthenticationFailedException.SignInFailed);
        }

        var grants = await accounts.GetGrantsAsync(account.UserId, account.TenantId, cancellationToken);
        var accessToken = tokens.Issue(account.UserId, account.TenantId, grants.Permissions);

        // Each sign-in starts a new refresh token family, so reuse detected in one session (one device)
        // does not end the others. Only while the password checked is still the stored one: a password changed
        // since it was read (FR-A3) fails the sign-in, as a wrong password does.
        var refreshToken = await refreshTokens.IssueForSignInAsync(account.UserId, account.TenantId, account.PasswordHash, cancellationToken)
            ?? throw new AuthenticationFailedException(AuthenticationFailedException.SignInFailed);
        return new AuthSession(accessToken, refreshToken);
    }
}
