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
    /// <param name="isDemo">True only for the seeded demo accounts (FR-A4).</param>
    public AppUser(string email, string displayName, string passwordHash, bool isDemo = false)
    {
        Email = UserFields.Email(email);
        DisplayName = UserFields.DisplayName(displayName);
        PasswordHash = UserFields.PasswordHash(passwordHash);
        Status = UserStatus.Active;
        IsDemo = isDemo;
    }

    public Guid TenantId { get; private set; }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public string PasswordHash { get; private set; }

    public UserStatus Status { get; private set; }

    public bool IsDemo { get; private set; }

    /// <summary>
    /// Set for a user given a temporary password (FR-A1, FR-T5); cleared when they choose their own.
    /// </summary>
    public bool MustChangePassword { get; private set; }

    /// <summary>A new user with a temporary password (FR-T5): they must change it (FR-A1).</summary>
    public static AppUser WithTemporaryPassword(string email, string displayName, string passwordHash) =>
        new(email, displayName, passwordHash) { MustChangePassword = true };

    /// <summary>
    /// Changes the name shown for the user (FR-U1), through the organisation (the Org Admin). A shared account is
    /// refused whatever the name, the same name included: only the Super Admin may rename it (FR-A4).
    /// </summary>
    /// <exception cref="DemoAccountRestrictedException">This is a shared account.</exception>
    public void Rename(string displayName)
    {
        DemoAccountRules.EnsureOrganisationMayChange(this);
        DisplayName = UserFields.DisplayName(displayName);
    }

    /// <summary>Replaces the password hash (FR-A3).</summary>
    /// <exception cref="DemoAccountRestrictedException">This is a demo account (FR-A4).</exception>
    public void ChangePassword(string passwordHash)
    {
        DemoAccountRules.EnsureMayChangePassword(this);
        PasswordHash = UserFields.PasswordHash(passwordHash);
        MustChangePassword = false;
    }
}
