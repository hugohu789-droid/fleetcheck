namespace FleetCheck.Application.Auth;

/// <summary>
/// Deletes refresh token rows <c>RefreshTokenBase.KeptAfterEnd</c> (30 days) after they expired or were
/// revoked (FR-A2). Implemented in Infrastructure; run daily by the API's cleanup job.
/// </summary>
public interface IRefreshTokenCleanup
{
    /// <summary>
    /// Every organisation's tokens, each inside <see cref="Common.TenantScope"/> for that organisation (SPEC 7.1
    /// rule 4), then the Super Admin's tokens, which belong to no organisation.
    /// </summary>
    Task RunAsync(CancellationToken cancellationToken);

    /// <summary>The current organisation's tokens only. Throws <see cref="Common.TenantContextMissingException"/> with no tenant scope.</summary>
    /// <returns>The number of rows deleted.</returns>
    Task<int> DeleteOrganisationTokensAsync(CancellationToken cancellationToken);
}
