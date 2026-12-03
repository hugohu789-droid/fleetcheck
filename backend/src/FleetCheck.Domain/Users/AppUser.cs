using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Users;

/// <summary>
/// A user of one organisation: Org Admin or Org User (SPEC 3.1). Super Admins belong to no
/// organisation and are <see cref="PlatformUser"/>s instead.
/// </summary>
/// <remarks>
/// Sign-in is by email alone (FR-A1), so the email is unique across all organisations: the database
/// has a unique index on lower(email) (docs/database.md). No index covers app_user and platform_user
/// together, so the code that creates users (FR-U1, not built yet) must refuse an email a platform user
/// already has. Until then, sign-in refuses an email found in both tables.
/// </remarks>
public sealed class AppUser : Entity, ITenantOwned, IUserAccount
{
    public AppUser(string email, string displayName, string passwordHash)
    {
        Email = UserFields.Email(email);
        DisplayName = UserFields.DisplayName(displayName);
        PasswordHash = UserFields.PasswordHash(passwordHash);
        Status = UserStatus.Active;
    }

    public Guid TenantId { get; private set; }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public UserStatus Status { get; private set; }
}
