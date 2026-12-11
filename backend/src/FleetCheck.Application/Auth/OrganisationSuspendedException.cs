namespace FleetCheck.Application.Auth;

/// <summary>
/// Sign-in with the right password by a user of a suspended or cancelled organisation (specs/auth.md, FR-A1,
/// organisation not active). Returned as 403 problem details with its own type, so the sign-in page can say why.
/// Thrown only after the password is checked, so the status is never told to someone without it.
/// </summary>
public sealed class OrganisationSuspendedException()
    : Exception("Your organisation's access has been suspended. Contact FleetCheck support.");
