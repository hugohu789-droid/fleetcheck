using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Common;

/// <summary>Refuses a platform user where a permission both kinds of user hold is about an organisation's vehicles.</summary>
public static class OrganisationUserGuard
{
    /// <exception cref="ForbiddenException">A platform user: they belong to no organisation.</exception>
    public static void EnsureOrganisationUser(this ICurrentUser user)
    {
        // The Super Admin holds dashboard:read and todo:read for the platform dashboard and to-dos, which come later.
        if (user.Kind != ActorKind.AppUser)
        {
            throw new ForbiddenException("A platform user has no organisation dashboard or to-dos.");
        }
    }
}
