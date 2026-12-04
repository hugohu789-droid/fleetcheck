namespace FleetCheck.Application.Auth;

/// <summary>An account found by email at sign-in, organisation user or platform user.</summary>
/// <param name="TenantId">The user's organisation; null for a platform user (Super Admin).</param>
public sealed record SignInAccount(Guid UserId, Guid? TenantId, string PasswordHash, bool IsActive);

/// <summary>A user's profile fields.</summary>
/// <param name="IsDemo">One of the seeded demo accounts, whose credentials are public (FR-A4).</param>
/// <param name="OrganisationName">The name of the user's organisation; null for a platform user (Super Admin).</param>
public sealed record UserAccount(Guid Id, string Email, string DisplayName, bool IsActive, bool IsDemo, string? OrganisationName);

/// <summary>A user's role codes and the permission codes they grant.</summary>
public sealed record AccountGrants(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

/// <summary>User accounts as sign-in and the session see them. Implemented in Infrastructure.</summary>
public interface IUserAccounts
{
    /// <summary>
    /// The one account, in any organisation or among platform users, whose email is
    /// <paramref name="normalisedEmail"/> (trimmed, lower case). Null when there is none, or more than one.
    /// </summary>
    Task<SignInAccount?> FindForSignInAsync(string normalisedEmail, CancellationToken cancellationToken);

    /// <summary>
    /// The user with <paramref name="userId"/> in organisation <paramref name="tenantId"/>, or the
    /// platform user with that ID when <paramref name="tenantId"/> is null. Null when not found there.
    /// </summary>
    Task<UserAccount?> FindAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>The roles and permissions of the user, looked up in the same place as <see cref="FindAsync"/>.</summary>
    Task<AccountGrants> GetGrantsAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);
}
