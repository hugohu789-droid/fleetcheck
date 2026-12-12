using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Users;

/// <summary>A new user's fields (FR-U1), as the validator passed them.</summary>
public sealed record NewUser(string Email, string DisplayName, string? Phone, string? JobTitle, IReadOnlyList<Guid> Roles);

/// <summary>An edit of a user's fields and roles (FR-U1); <paramref name="Roles"/> null keeps the user's roles.</summary>
public sealed record UserChanges(string DisplayName, string? Phone, string? JobTitle, IReadOnlyList<Guid>? Roles);

/// <summary>
/// Changes to the current organisation's users, through the tenant filter. Implemented in Infrastructure. Every write
/// that can change how many active Org Admins there are locks the organisation's row first, so two such writes run one
/// after the other (specs/users.md: at least one active Org Admin, and later the user limit).
/// </summary>
/// <remarks>
/// Shared accounts (FR-A4) are refused with <see cref="DemoAccountRestrictedException"/>; a user of another
/// organisation, like a made-up ID, with <see cref="NotFoundException"/>; a stale <c>rowVersion</c> with
/// <see cref="ConflictException"/>.
/// </remarks>
public interface IUserUpdates
{
    /// <summary>Creates the user with a temporary password and "must change password" set; returns both.</summary>
    /// <exception cref="FieldInvalidException">On <c>email</c>: an organisation user or a platform user already has it. On <c>roles</c>: not an active role of this organisation.</exception>
    Task<(Guid Id, string TemporaryPassword)> CreateAsync(NewUser user, CancellationToken cancellationToken);

    /// <summary>Changes the user's fields and replaces their roles.</summary>
    /// <param name="actorId">The signed-in Org Admin, who cannot remove their own <c>org_admin</c> role.</param>
    /// <exception cref="FieldInvalidException">On <c>roles</c>: the actor removes their own <c>org_admin</c> role, or one is not an active role of this organisation.</exception>
    /// <exception cref="LastOrgAdminException">The change would leave the organisation without an active Org Admin.</exception>
    Task UpdateAsync(Guid id, UserChanges changes, uint rowVersion, Guid actorId, CancellationToken cancellationToken);

    /// <summary>Disables the user and revokes all their refresh tokens in the same transaction.</summary>
    /// <exception cref="LastOrgAdminException">The user is the organisation's last active Org Admin.</exception>
    Task DisableAsync(Guid id, uint rowVersion, Guid actorId, CancellationToken cancellationToken);

    /// <summary>Lets a disabled user sign in again.</summary>
    Task EnableAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);

    /// <summary>
    /// Gives the user a new temporary password with "must change password" set, and revokes all their refresh tokens
    /// in the same transaction; returns the password.
    /// </summary>
    Task<string> ResetPasswordAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);
}
