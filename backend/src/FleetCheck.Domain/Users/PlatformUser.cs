using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>
/// A user of the platform itself, not of an organisation: the Super Admin (SPEC 3.1). Kept apart from
/// <see cref="AppUser"/> so organisation users stay a plain tenant-owned table.
/// </summary>
public sealed class PlatformUser : Entity, IUserAccount
{
    /// <param name="isDemo">True only for the seeded demo accounts (FR-A4).</param>
    public PlatformUser(string email, string displayName, string passwordHash, bool isDemo = false)
    {
        Email = UserFields.Email(email);
        DisplayName = UserFields.DisplayName(displayName);
        PasswordHash = UserFields.PasswordHash(passwordHash);
        Status = UserStatus.Active;
        IsDemo = isDemo;
    }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public UserStatus Status { get; private set; }

    public bool IsDemo { get; private set; }

    /// <summary>
    /// Disables the account: sign-in and refresh refuse it (FR-A1, FR-A2). Today only the old public Super Admin's
    /// retirement at start-up calls it (FR-A4); its refresh tokens are revoked by the caller, in the same transaction.
    /// </summary>
    public void Disable() => Status = UserStatus.Disabled;

    /// <summary>Replaces the password hash (FR-A3).</summary>
    /// <exception cref="DemoAccountRestrictedException">This is a demo account (FR-A4).</exception>
    public void ChangePassword(string passwordHash)
    {
        DemoAccountRules.EnsureMayChangePassword(this);
        PasswordHash = UserFields.PasswordHash(passwordHash);
    }
}
