using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Authorization;

/// <summary>Whether an organisation's role can be given to users.</summary>
public enum OrganisationRoleStatus
{
    Active,

    /// <summary>Cannot be given, and grants nothing to a user who still holds it.</summary>
    Disabled,
}

/// <summary>
/// A role of one organisation (specs/roles-and-permissions.md, 3.4): its own copy of a template, or one its Org Admin
/// made. Its permissions are <see cref="OrganisationRolePermission"/> rows.
/// </summary>
public sealed class OrganisationRole : Entity, ITenantOwned
{
    /// <summary>
    /// Starts the code of every role an organisation makes. No template's code starts with it (a test checks), now or
    /// later, so a role of the organisation's own is never mistaken for a template's copy.
    /// </summary>
    public const string OwnCodePrefix = "custom_";

    private OrganisationRole(string code, string name, VehicleScope vehicleScope, Guid? templateRoleId)
    {
        Code = code;
        Name = name;
        VehicleScope = vehicleScope;
        TemplateRoleId = templateRoleId;
        Status = OrganisationRoleStatus.Active;
    }

    public Guid TenantId { get; private set; }

    /// <summary>The template's code for a copy; generated for the organisation's own role. Never changes.</summary>
    public string Code { get; private set; }

    public string Name { get; private set; }

    public VehicleScope VehicleScope { get; private set; }

    /// <summary>The template it was copied from; null for the organisation's own role.</summary>
    public Guid? TemplateRoleId { get; private set; }

    public OrganisationRoleStatus Status { get; private set; }

    /// <summary>The Organisation Admin role: never disabled, and it keeps its users and roles permissions.</summary>
    public bool IsProtected => Code == Role.OrganisationAdminCode;

    /// <summary>The organisation's copy of a template.</summary>
    /// <exception cref="InvalidOperationException">The role is a platform role. FR-U2: nobody in an organisation can be given Super Admin.</exception>
    public static OrganisationRole CopyOf(Role template) =>
        template.Scope == RoleScope.Organisation
            ? new OrganisationRole(template.Code, template.Name, template.VehicleScope, template.Id)
            : throw new InvalidOperationException($"Role {template.Code} is a platform role and cannot be given to an organisation.");

    /// <summary>A role the organisation makes itself.</summary>
    /// <param name="unique">A new unique ID for the code; the organisation never chooses it.</param>
    public static OrganisationRole Own(string name, VehicleScope vehicleScope, Guid unique) =>
        new($"{OwnCodePrefix}{unique:N}", RoleFields.Name(name), vehicleScope, templateRoleId: null);

    public void Rename(string name) => Name = RoleFields.Name(name);

    /// <exception cref="InvalidOperationException">The Organisation Admin role always reaches every vehicle.</exception>
    public void ChangeVehicleScope(VehicleScope vehicleScope) => VehicleScope = RoleFields.Scope(vehicleScope, IsProtected);

    /// <exception cref="InvalidOperationException">The Organisation Admin role, without which nobody could manage the organisation.</exception>
    public void Disable()
    {
        if (IsProtected)
        {
            throw new InvalidOperationException("The Organisation Admin role cannot be disabled.");
        }

        Status = OrganisationRoleStatus.Disabled;
    }

    public void Enable() => Status = OrganisationRoleStatus.Active;
}
