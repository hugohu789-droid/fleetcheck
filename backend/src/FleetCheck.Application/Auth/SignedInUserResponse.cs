namespace FleetCheck.Application.Auth;

/// <summary>Body of <c>GET /api/auth/me</c>: the signed-in user and what they may do, read from the database.</summary>
/// <param name="IsPlatformUser">True for a Super Admin, who belongs to no organisation (SPEC 3.1).</param>
/// <param name="Roles">Role codes, e.g. <c>org_admin</c>.</param>
/// <param name="Permissions">Permission codes the roles grant (SPEC 3.2); the front end builds the menu from them.</param>
/// <param name="OrganisationName">The user's organisation, shown in the sidebar; null for a Super Admin.</param>
/// <param name="IsDemo">One of the public demo accounts (FR-A4); the header shows a "Demo" tag.</param>
/// <param name="MustChangePassword">Signed in with a temporary password (FR-A1): the front end sends the account to change it.</param>
public sealed record SignedInUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsPlatformUser,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    string? OrganisationName,
    bool IsDemo,
    bool MustChangePassword);
