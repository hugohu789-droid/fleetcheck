namespace FleetCheck.Application.Users;

/// <summary>
/// A change that would leave the organisation without an active Org Admin (specs/users.md): disabling its last one, or
/// removing their <c>org_admin</c> role. Returned as 409 problem details with its own type.
/// </summary>
public sealed class LastOrgAdminException()
    : Exception("The organisation must keep at least one active Org Admin.");

/// <summary>An Org Admin disabling themselves (specs/users.md): 400 problem details.</summary>
public sealed class SelfDisableException()
    : Exception("You cannot disable your own account.");
