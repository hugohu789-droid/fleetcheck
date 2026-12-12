namespace FleetCheck.Application.Users;

/// <summary>
/// A change that would leave the organisation without an active Org Admin (specs/users.md): disabling its last one, or
/// removing their <c>org_admin</c> role. Returned as 409 problem details with its own type.
/// </summary>
public sealed class LastOrgAdminException()
    : Exception("The organisation must keep at least one active Org Admin.");

/// <summary>
/// An Org Admin disabling themselves or resetting their own password (specs/users.md): 400 problem details with its own
/// type. A self-reset would sign them out with a password only shown on the page that sign-out leaves.
/// </summary>
public sealed class SelfChangeException(string message) : Exception(message)
{
    public static SelfChangeException Disable() => new("You cannot disable your own account.");

    public static SelfChangeException ResetPassword() =>
        new("You cannot reset your own password here. Change it on your profile page.");
}
