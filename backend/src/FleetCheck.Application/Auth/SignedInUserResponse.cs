namespace FleetCheck.Application.Auth;

/// <summary>Body of <c>GET /api/auth/me</c>: the signed-in user and what they may do, read from the database.</summary>
/// <param name="IsPlatformUser">True for a Super Admin, who belongs to no organisation (SPEC 3.1).</param>
/// <param name="Roles">Role codes, e.g. <c>org_admin</c>.</param>
/// <param name="Permissions">Permission codes the roles grant (SPEC 3.2); the front end builds the menu from them.</param>
public sealed record SignedInUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsPlatformUser,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);
