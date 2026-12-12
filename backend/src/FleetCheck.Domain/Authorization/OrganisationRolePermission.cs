using System.Diagnostics.CodeAnalysis;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Authorization;

/// <summary>A permission granted to an organisation's role.</summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Named after its table, as RolePermission; not a .NET security permission type.")]
public sealed class OrganisationRolePermission : Entity, ITenantOwned
{
    public OrganisationRolePermission(Guid organisationRoleId, Guid permissionId)
    {
        OrganisationRoleId = organisationRoleId;
        PermissionId = permissionId;
    }

    public Guid TenantId { get; private set; }

    public Guid OrganisationRoleId { get; private set; }

    public Guid PermissionId { get; private set; }
}
