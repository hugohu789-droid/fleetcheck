namespace FleetCheck.Application.Auth;

/// <summary>Issues the signed access token (FR-A2). Implemented in Api.</summary>
public interface IAccessTokenIssuer
{
    /// <param name="tenantId">The user's organisation; null for a platform user, whose token has no tenant.</param>
    /// <param name="permissions">Permission codes carried as claims, checked by the policies (SPEC 3.2).</param>
    AccessTokenResponse Issue(Guid userId, Guid? tenantId, IReadOnlyCollection<string> permissions);
}
