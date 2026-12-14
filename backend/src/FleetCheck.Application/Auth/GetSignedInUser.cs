using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Application.Files;

namespace FleetCheck.Application.Auth;

/// <summary>
/// Use case for <c>GET /api/auth/me</c>: the signed-in user and their current roles and permissions,
/// read from the database rather than from the token, so a change since sign-in shows.
/// </summary>
public sealed class GetSignedInUser(ICurrentUser currentUser, ICurrentTenant currentTenant, IUserAccounts accounts, IFileStore files, DemoOptions demo)
{
    /// <exception cref="AuthenticationFailedException">The token's user is not found in the token's organisation, or is disabled.</exception>
    public async Task<SignedInUserResponse> ExecuteAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);

        // The organisation is the token's (SPEC 7.1 rule 1). The user is looked up only there, so a token
        // naming another organisation's user finds nobody.
        var tenantId = currentTenant.TenantId;
        var account = await accounts.FindAsync(userId, tenantId, cancellationToken);
        if (account is null || !account.IsActive)
        {
            throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);
        }

        var grants = await accounts.GetGrantsAsync(userId, tenantId, cancellationToken);
        return new SignedInUserResponse(
            account.Id,
            account.Email,
            account.DisplayName,
            IsPlatformUser: tenantId is null,
            grants.Roles,
            grants.Permissions,
            account.OrganisationName,
            account.IsDemo,
            account.MustChangePassword,
            await accounts.FindDriverAsync(userId, tenantId, cancellationToken),
            files.IsEnabled,
            account.MaxFileSizeMb,
            account.TimeZone,
            demo.Enabled);
    }
}
