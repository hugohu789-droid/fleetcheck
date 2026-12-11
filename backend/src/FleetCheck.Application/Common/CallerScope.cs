using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Common;

/// <summary>
/// Which of the organisation's vehicles the caller's dashboard and to-dos cover (SPEC 3.3; Permissions, limits within
/// a code): the Org Admin's cover the whole organisation, an Org User's only the vehicles assigned to them.
/// </summary>
public static class CallerScope
{
    /// <summary>
    /// True for the whole organisation, false for the caller's assigned vehicles only. Whole organisation is told by
    /// <see cref="Permissions.VehicleWrite"/>, which only the Org Admin holds of the two organisation roles.
    /// </summary>
    /// <exception cref="ForbiddenException">A platform user: they belong to no organisation.</exception>
    public static bool WholeOrganisation(ICurrentUser user)
    {
        // The Super Admin holds dashboard:read and todo:read for the platform dashboard and to-dos, which come later.
        if (user.Kind != ActorKind.AppUser)
        {
            throw new ForbiddenException("A platform user has no organisation dashboard or to-dos.");
        }

        return user.Holds(Permissions.VehicleWrite);
    }
}
