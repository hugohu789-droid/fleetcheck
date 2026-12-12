using FleetCheck.Domain.Users;

namespace FleetCheck.Domain.Authorization;

/// <summary>The rules for a role's name, a template's or an organisation's own (specs/roles-and-permissions.md, 3.5).</summary>
public static class RoleFields
{
    public const int NameMaxLength = 50;

    /// <summary>Trimmed, 1 to 50 characters, plain text.</summary>
    public static string Name(string name) =>
        UserFields.Optional(name, NameMaxLength, nameof(name)) ?? throw new ArgumentException("A role needs a name.", nameof(name));
}
