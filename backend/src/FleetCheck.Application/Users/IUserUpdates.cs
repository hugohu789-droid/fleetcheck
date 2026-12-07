using FleetCheck.Application.Common;

namespace FleetCheck.Application.Users;

/// <summary>Changes to the current organisation's users, through the tenant filter. Implemented in Infrastructure.</summary>
public interface IUserUpdates
{
    /// <summary>Renames the current organisation's user, if <paramref name="rowVersion"/> is still the stored one.</summary>
    /// <exception cref="NotFoundException">No such user in the current organisation (SPEC 7.1 rule 7).</exception>
    /// <exception cref="ConflictException">The user changed since the caller read <paramref name="rowVersion"/>.</exception>
    Task RenameAsync(Guid id, string displayName, uint rowVersion, CancellationToken cancellationToken);
}
