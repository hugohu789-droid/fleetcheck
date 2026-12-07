using FleetCheck.Application.Common;

namespace FleetCheck.Application.Users;

/// <summary>Use case for <c>GET /api/users/{id}</c>: one user of the signed-in Org Admin's organisation (FR-U1, FR-U2).</summary>
public sealed class GetUser(IUsers users)
{
    /// <exception cref="NotFoundException">
    /// No such user in the current organisation, whether the ID is made up or another organisation's (SPEC 7.1 rule 7).
    /// </exception>
    public async Task<UserResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken) =>
        await users.FindAsync(id, cancellationToken) ?? throw new NotFoundException("User", id);
}
