using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Auth;

/// <summary>Loads and saves the signed-in account for a password change (FR-A3). Implemented in Infrastructure.</summary>
public interface IPasswordChanges
{
    /// <summary>
    /// The user with <paramref name="userId"/> in the signed-in organisation, or the platform user with that ID
    /// when <paramref name="tenantId"/> is null; tracked, so <see cref="SaveAsync"/> writes its change. Null
    /// when not found.
    /// </summary>
    Task<IUserAccount?> FindAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the account found by <see cref="FindAsync"/> and, in the same transaction, revokes every refresh
    /// token family of the account except the one of <paramref name="refreshToken"/>, kept only when it is a
    /// live token of this account (SPEC FR-A3). With no such token, every family is revoked.
    /// </summary>
    /// <exception cref="Common.ConcurrencyConflictException">The account row was changed by another request since it was loaded.</exception>
    Task SaveAsync(IUserAccount account, Guid userId, Guid? tenantId, string? refreshToken, CancellationToken cancellationToken);
}
