namespace FleetCheck.Domain.Users;

/// <summary>Whether a user may sign in (FR-U1: users are disabled, never deleted).</summary>
public enum UserStatus
{
    Active,
    Disabled,
}
