using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>A role held by a platform user.</summary>
public sealed class PlatformUserRole : Entity
{
    /// <exception cref="InvalidOperationException">The role is an organisation role, which means nothing outside an organisation.</exception>
    public PlatformUserRole(Guid platformUserId, Role role)
    {
        if (role.Scope != RoleScope.Platform)
        {
            throw new InvalidOperationException($"Role {role.Code} is an organisation role and cannot be given to a platform user.");
        }

        PlatformUserId = platformUserId;
        RoleId = role.Id;
    }

    // For EF Core, which sets the stored values.
    private PlatformUserRole()
    {
    }

    public Guid PlatformUserId { get; private set; }

    public Guid RoleId { get; private set; }
}
