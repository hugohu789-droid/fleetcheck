using FleetCheck.Domain.Authorization;

namespace FleetCheck.Application.Authorization;

/// <summary>
/// Which permissions a role may hold (specs/roles-and-permissions.md, 3.5), for an organisation's roles and the templates
/// alike. Pure functions of the codes.
/// </summary>
public static class RolePermissionRules
{
    /// <summary>
    /// Held by the Organisation Admin role only. Whoever holds one can make themselves or anyone an Org Admin (give a
    /// role, reset an Org Admin's password, add permissions to their own role), so in any other role it would be an Org
    /// Admin in all but name.
    /// </summary>
    private static readonly HashSet<string> _adminOnly = new(StringComparer.Ordinal) { Permissions.UserWrite, Permissions.RoleWrite };

    /// <summary>Never removed from the Organisation Admin role, so an organisation can always manage itself.</summary>
    private static readonly string[] _protected = [Permissions.UserRead, Permissions.UserWrite, Permissions.RoleRead, Permissions.RoleWrite];

    public static bool IsAdminOnly(string code) => _adminOnly.Contains(code);

    /// <summary>False for an unknown code, null, and a permission only a platform role may hold.</summary>
    public static bool IsOrganisationPermission(string? code) =>
        code is not null && Permissions.ByCode.TryGetValue(code, out var permission) && permission.Scope == RoleScope.Organisation;

    /// <summary>The first view permission that one of <paramref name="codes"/> needs and that is not among them; null when none is missing.</summary>
    public static string? MissingView(IReadOnlyCollection<string> codes) =>
        codes.Select(c => Permissions.ByCode[c].Requires).FirstOrDefault(view => view is not null && !codes.Contains(view));

    /// <summary>Why the role may not hold exactly <paramref name="codes"/>; null when it may.</summary>
    /// <param name="isOrganisationAdmin">The Organisation Admin role or template.</param>
    public static string? Problem(IReadOnlyCollection<string> codes, bool isOrganisationAdmin)
    {
        if (isOrganisationAdmin)
        {
            return _protected.All(codes.Contains) ? null : "The Organisation Admin role keeps its users and roles permissions.";
        }

        return codes.Any(IsAdminOnly) ? "Only the Organisation Admin role can manage users and roles." : null;
    }
}
