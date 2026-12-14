namespace FleetCheck.Application.Auth;

/// <summary>An account found by email at sign-in, organisation user or platform user.</summary>
/// <param name="TenantId">The user's organisation; null for a platform user (Super Admin).</param>
public sealed record SignInAccount(Guid UserId, Guid? TenantId, string PasswordHash, bool IsActive);

/// <summary>What sign-in found for an email.</summary>
/// <param name="Account">The one account with that email; null when there is none, or more than one.</param>
/// <param name="Ambiguous">More than one account has that email (one in each table), so none is used.</param>
public sealed record SignInSearch(SignInAccount? Account, bool Ambiguous);

/// <summary>A user's profile fields.</summary>
/// <param name="IsDemo">One of the seeded demo accounts, whose credentials are public (FR-A4).</param>
/// <param name="OrganisationName">The name of the user's organisation; null for a platform user (Super Admin).</param>
/// <param name="MustChangePassword">Signed in with a temporary password (FR-A1); always false for a platform user, who has no such mark yet.</param>
/// <param name="MaxFileSizeMb">The organisation's limit of a photo; null for a platform user.</param>
/// <param name="TimeZone">The organisation's time zone; null for a platform user.</param>
public sealed record UserAccount(Guid Id, string Email, string DisplayName, bool IsActive, bool IsDemo, string? OrganisationName, bool MustChangePassword, int? MaxFileSizeMb, string? TimeZone);

/// <summary>A user's roles and the permission codes they grant.</summary>
public sealed record AccountGrants(IReadOnlyList<SignedInRole> Roles, IReadOnlyList<string> Permissions);

/// <summary>User accounts as sign-in and the session see them. Implemented in Infrastructure.</summary>
public interface IUserAccounts
{
    /// <summary>
    /// The one account, in any organisation or among platform users, whose email is
    /// <paramref name="normalisedEmail"/> (trimmed, lower case); none when there is none, or more than one.
    /// </summary>
    Task<SignInSearch> FindForSignInAsync(string normalisedEmail, CancellationToken cancellationToken);

    /// <summary>
    /// The user with <paramref name="userId"/> in organisation <paramref name="tenantId"/>, or the
    /// platform user with that ID when <paramref name="tenantId"/> is null. Null when not found there.
    /// </summary>
    Task<UserAccount?> FindAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>The roles and permissions of the user, looked up in the same place as <see cref="FindAsync"/>.</summary>
    Task<AccountGrants> GetGrantsAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the users of organisation <paramref name="tenantId"/> may sign in and refresh: trial or active (FR-T1).
    /// Always true for a platform user (null), who belongs to no organisation.
    /// </summary>
    Task<bool> IsOrganisationOpenAsync(Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Whether the user is still marked "must change password" (FR-A1), read from the database on every request so a
    /// change applies at once. False for a platform user (null organisation) and for a user not found there.
    /// </summary>
    Task<bool> MustChangePasswordAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>The organisation's active driver linked to the user; null when there is none, and for a platform user.</summary>
    Task<SignedInDriver?> FindDriverAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);
}
