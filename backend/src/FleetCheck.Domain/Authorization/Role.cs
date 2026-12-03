using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Authorization;

/// <summary>
/// A set of permissions (SPEC 3.2). The three system roles are seeded by migration and fixed in the demo
/// release; the model allows more roles later (the role editor, Release 3).
/// </summary>
public sealed class Role : Entity
{
    public Role(string code, string name, RoleScope scope, bool isSystem)
    {
        Code = code;
        Name = name;
        Scope = scope;
        IsSystem = isSystem;
    }

    /// <summary>Stable code, e.g. <c>org_admin</c>.</summary>
    public string Code { get; private set; }

    public string Name { get; private set; }

    public RoleScope Scope { get; private set; }

    /// <summary>Seeded by the platform; cannot be changed or removed by users.</summary>
    public bool IsSystem { get; private set; }
}
