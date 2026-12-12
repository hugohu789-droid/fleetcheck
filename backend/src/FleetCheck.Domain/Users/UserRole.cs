using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>A role held by an organisation user: always one of their own organisation's roles (specs/roles-and-permissions.md, 3.4).</summary>
public sealed class UserRole : Entity, ITenantOwned
{
    public UserRole(Guid appUserId, OrganisationRole role)
    {
        AppUserId = appUserId;
        OrganisationRoleId = role.Id;
        RoleId = role.TemplateRoleId;
    }

    // For EF Core, which sets the stored values.
    private UserRole()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AppUserId { get; private set; }

    /// <summary>The organisation's role. Null only on a row the version before organisation roles wrote while this one deployed.</summary>
    public Guid? OrganisationRoleId { get; private set; }

    /// <summary>
    /// The template the role was copied from, null for an organisation's own role. Read only by the version before
    /// organisation roles, during the deploy; a later migration drops it.
    /// </summary>
    public Guid? RoleId { get; private set; }
}
