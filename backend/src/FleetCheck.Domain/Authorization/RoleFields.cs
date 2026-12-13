using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Authorization;

/// <summary>The rules for a role's fields, a template's or an organisation's own (specs/roles-and-permissions.md, 3.5).</summary>
public static class RoleFields
{
    public const int NameMaxLength = 50;

    /// <summary>Trimmed, 1 to 50 characters, plain text.</summary>
    public static string Name(string name) =>
        UserFields.Optional(name, NameMaxLength, nameof(name)) ?? throw new ArgumentException("A role needs a name.", nameof(name));

    /// <summary>The Organisation Admin role reaches every vehicle, so somebody in an organisation always can (3.6).</summary>
    public static VehicleScope Scope(VehicleScope vehicleScope, bool isOrganisationAdmin) =>
        isOrganisationAdmin && vehicleScope != VehicleScope.All
            ? throw new InvalidOperationException("The Organisation Admin role reaches every vehicle.")
            : vehicleScope;
}
