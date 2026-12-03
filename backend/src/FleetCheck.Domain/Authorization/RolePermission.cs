using System.Diagnostics.CodeAnalysis;
using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Authorization;

/// <summary>A permission granted to a role.</summary>
// The name matches its table (SPEC 8.1). CA1711 reserves the suffix for .NET's old code access
// security permission types, which this is not.
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Named after the SPEC 8.1 table; not a .NET security permission type.")]
public sealed class RolePermission : Entity
{
    public RolePermission(Guid roleId, Guid permissionId)
    {
        RoleId = roleId;
        PermissionId = permissionId;
    }

    public Guid RoleId { get; private set; }

    public Guid PermissionId { get; private set; }
}
