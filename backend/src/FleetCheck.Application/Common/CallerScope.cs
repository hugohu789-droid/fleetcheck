using FleetCheck.Domain.Logs;

namespace FleetCheck.Application.Common;

/// <summary>
/// Which of the organisation's vehicles the caller's dashboard and to-dos cover: the whole organisation for every role,
/// until a role has a vehicle scope (specs/roles-and-permissions.md, 3.5; task 5).
/// </summary>
public static class CallerScope
{
    /// <summary>
    /// True for the whole organisation, which is every role today. Task 5 answers false for a user whose roles are all
    /// limited to their assigned vehicles.
    /// </summary>
    /// <exception cref="ForbiddenException">A platform user: they belong to no organisation.</exception>
    public static bool WholeOrganisation(ICurrentUser user)
    {
        // The Super Admin holds dashboard:read and todo:read for the platform dashboard and to-dos, which come later.
        if (user.Kind != ActorKind.AppUser)
        {
            throw new ForbiddenException("A platform user has no organisation dashboard or to-dos.");
        }

        return true;
    }
}
