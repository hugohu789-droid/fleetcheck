using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Auth;

/// <summary>Starts a password change of the signed-in account (FR-A3). Implemented in Infrastructure.</summary>
public interface IPasswordChanges
{
    /// <summary>
    /// Opens a transaction and locks the account row: the user with <paramref name="userId"/> in the signed-in
    /// organisation, or the platform user with that ID when <paramref name="tenantId"/> is null. Null when not found.
    /// </summary>
    Task<IPasswordChange?> BeginAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);
}

/// <summary>
/// A password change in progress: one transaction holding the account row's lock until it is committed or
/// disposed (disposing without committing rolls back). While it is held, no other password change and no sign-in
/// of the account can finish, so the password checked against <see cref="Account"/> is the one being replaced.
/// </summary>
public interface IPasswordChange : IAsyncDisposable
{
    IUserAccount Account { get; }

    /// <summary>
    /// Saves the account's new password hash and, in the same transaction, revokes every refresh token family of
    /// the account except the one of <paramref name="refreshToken"/>, kept only when it is a live token of this
    /// account (SPEC FR-A3); with no such token, every family is revoked. Then commits.
    /// </summary>
    Task CommitAsync(string? refreshToken, CancellationToken cancellationToken);
}
