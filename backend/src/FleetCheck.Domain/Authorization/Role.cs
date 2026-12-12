using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Authorization;

/// <summary>
/// A role kept by the platform (SPEC 3.2; specs/roles-and-permissions.md, 3.4): the Super Admin's, or a template
/// (<see cref="RoleScope.Organisation"/>) copied into each new organisation as an <see cref="OrganisationRole"/>. An
/// organisation's user holds the copy, never the template.
/// </summary>
public sealed class Role : Entity
{
    /// <summary>The template, and each organisation's copy of it, whose users and roles permissions cannot be removed.</summary>
    public const string OrganisationAdminCode = "org_admin";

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

    /// <summary>Seeded by the platform, never added or removed by users. The Super Admin may rename a template and change its permissions.</summary>
    public bool IsSystem { get; private set; }

    /// <summary>A new name for a template (the Super Admin).</summary>
    public void Rename(string name) => Name = RoleFields.Name(name);
}
