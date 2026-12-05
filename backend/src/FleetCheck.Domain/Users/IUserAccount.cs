namespace FleetCheck.Domain.Users;

/// <summary>What organisation users and platform users (Super Admins) have in common: a sign-in.</summary>
public interface IUserAccount
{
    string Email { get; }

    string DisplayName { get; }

    string PasswordHash { get; }

    UserStatus Status { get; }

    /// <summary>One of the seeded demo accounts, whose credentials are public (FR-A4); see <see cref="DemoAccountRules"/>.</summary>
    bool IsDemo { get; }

    /// <summary>Replaces the password hash (FR-A3).</summary>
    /// <exception cref="DemoAccountRestrictedException">This is a demo account (FR-A4).</exception>
    void ChangePassword(string passwordHash);
}
