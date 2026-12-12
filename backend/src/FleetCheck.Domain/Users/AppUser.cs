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

    public string? Phone { get; private set; }

    public string? JobTitle { get; private set; }

    /// <summary>When the user was disabled, and by whom (FR-U1); both null while active.</summary>
    public DateTimeOffset? DisabledAt { get; private set; }

    public Guid? DisabledBy { get; private set; }

    /// <summary>A new user with a temporary password (FR-T5, FR-U1): they must change it (FR-A1).</summary>
    public static AppUser WithTemporaryPassword(string email, string displayName, string passwordHash, string? phone = null, string? jobTitle = null) =>
        new(email, displayName, passwordHash)
        {
            MustChangePassword = true,
            Phone = UserFields.Optional(phone, UserFields.PhoneMaxLength, nameof(phone)),
            JobTitle = UserFields.Optional(jobTitle, UserFields.JobTitleMaxLength, nameof(jobTitle)),
        };

    /// <summary>The fields an Org Admin edits (FR-U1); the email is not one of them.</summary>
    /// <exception cref="DemoAccountRestrictedException">This is a shared account (FR-A4).</exception>
    public void UpdateProfile(string displayName, string? phone, string? jobTitle)
    {
        DemoAccountRules.EnsureOrganisationMayChange(this);
        DisplayName = UserFields.DisplayName(displayName);
        Phone = UserFields.Optional(phone, UserFields.PhoneMaxLength, nameof(phone));
        JobTitle = UserFields.Optional(jobTitle, UserFields.JobTitleMaxLength, nameof(jobTitle));
    }

    /// <summary>Stops the user signing in (FR-U1); users are disabled, never deleted. The caller revokes their sessions.</summary>
    /// <exception cref="DemoAccountRestrictedException">This is a shared account (FR-A4).</exception>
    public void Disable(Guid by, DateTimeOffset at)
    {
        DemoAccountRules.EnsureOrganisationMayChange(this);
        if (Status == UserStatus.Disabled)
        {
            return; // Already disabled: when and by whom stay the first disable's.
        }

        Status = UserStatus.Disabled;
        DisabledAt = at;
        DisabledBy = by;
    }

    /// <exception cref="DemoAccountRestrictedException">This is a shared account (FR-A4).</exception>
    public void Enable()
    {
        DemoAccountRules.EnsureOrganisationMayChange(this);
        Status = UserStatus.Active;
        DisabledAt = null;
        DisabledBy = null;
    }

    /// <summary>A new temporary password (FR-U1), which the user must change (FR-A1). The caller revokes their sessions.</summary>
    /// <exception cref="DemoAccountRestrictedException">This is a shared account (FR-A4), which could never clear the mark.</exception>
    public void ResetPassword(string passwordHash)
    {
        DemoAccountRules.EnsureOrganisationMayChange(this);
        PasswordHash = UserFields.PasswordHash(passwordHash);
        MustChangePassword = true;
    }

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
