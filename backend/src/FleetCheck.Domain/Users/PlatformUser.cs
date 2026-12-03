using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>
/// A user of the platform itself, not of an organisation: the Super Admin (SPEC 3.1). Kept apart from
/// <see cref="AppUser"/> so organisation users stay a plain tenant-owned table.
/// </summary>
public sealed class PlatformUser : Entity, IUserAccount
{
    public PlatformUser(string email, string displayName, string passwordHash)
    {
        Email = UserFields.Email(email);
        DisplayName = UserFields.DisplayName(displayName);
        PasswordHash = UserFields.PasswordHash(passwordHash);
        Status = UserStatus.Active;
    }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public UserStatus Status { get; private set; }
}
