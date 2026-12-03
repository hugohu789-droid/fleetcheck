using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>A role held by an organisation user.</summary>
public sealed class UserRole : Entity, ITenantOwned
{
    /// <exception cref="InvalidOperationException">The role is a platform role. FR-U2: nobody in an organisation can be given Super Admin.</exception>
    public UserRole(Guid appUserId, Role role)
    {
        if (role.Scope != RoleScope.Organisation)
        {
            throw new InvalidOperationException($"Role {role.Code} is a platform role and cannot be given to an organisation user.");
        }

        AppUserId = appUserId;
        RoleId = role.Id;
    }

    // For EF Core, which sets the stored values.
    private UserRole()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AppUserId { get; private set; }

    public Guid RoleId { get; private set; }
}
