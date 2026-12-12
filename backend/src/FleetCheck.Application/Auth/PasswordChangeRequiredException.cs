namespace FleetCheck.Application.Auth;

/// <summary>
/// A request by an account still marked "must change password" (specs/auth.md, FR-A1) to an endpoint other than
/// <c>GET /api/auth/me</c>, change password, refresh and logout. Returned as 403 problem details with its own type,
/// so a client can tell it apart; the front end itself sends the account to change its password from the
/// <c>mustChangePassword</c> of <c>GET /api/auth/me</c>.
/// </summary>
public sealed class PasswordChangeRequiredException()
    : Exception("Choose a new password before you continue.");
