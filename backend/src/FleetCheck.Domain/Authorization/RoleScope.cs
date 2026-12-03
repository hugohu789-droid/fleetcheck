namespace FleetCheck.Domain.Authorization;

/// <summary>Who a role can be given to (SPEC 3.1).</summary>
public enum RoleScope
{
    /// <summary>Platform users (the Super Admin).</summary>
    Platform,

    /// <summary>Users of one organisation (Org Admin, Org User).</summary>
    Organisation,
}
