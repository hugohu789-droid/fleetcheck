namespace FleetCheck.Application.Auth;

/// <summary>
/// A request by an account still marked "must change password" (specs/auth.md, FR-A1) to an endpoint other than
/// <c>GET /api/auth/me</c>, change password, refresh and logout. Returned as 403 problem details with its own type,
/// so the front end sends the account to the change-password page.
/// </summary>
public sealed class PasswordChangeRequiredException()
    : Exception("Choose a new password before you continue.");
