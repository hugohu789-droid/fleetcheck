namespace FleetCheck.Application.Auth;

/// <summary>Body of <c>GET /api/auth/me</c>: the signed-in user and what they may do, read from the database.</summary>
/// <param name="IsPlatformUser">True for a Super Admin, who belongs to no organisation (SPEC 3.1).</param>
/// <param name="Roles">The user's roles, by name.</param>
/// <param name="Permissions">Permission codes the roles grant (SPEC 3.2); the front end builds the menu from them.</param>
/// <param name="OrganisationName">The user's organisation, shown in the sidebar; null for a Super Admin.</param>
/// <param name="IsDemo">One of the public demo accounts (FR-A4); the header shows a "Demo" tag.</param>
/// <param name="MustChangePassword">Signed in with a temporary password (FR-A1): the front end sends the account to change it.</param>
public sealed record SignedInUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsPlatformUser,
    IReadOnlyList<SignedInRole> Roles,
    IReadOnlyList<string> Permissions,
    string? OrganisationName,
    bool IsDemo,
    bool MustChangePassword);

/// <summary>A role of the signed-in user.</summary>
/// <param name="Name">The role's name, which an organisation may have changed.</param>
public sealed record SignedInRole(string Code, string Name);
