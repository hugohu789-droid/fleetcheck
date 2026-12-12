namespace FleetCheck.Application.Users;

/// <summary>Which users a list shows, and in what order (specs/users.md, <c>GET /api/users</c>).</summary>
/// <param name="Search">Part of the name or email, any case; null for all.</param>
/// <param name="Status"><c>active</c> or <c>disabled</c>; null for both.</param>
/// <param name="Role">The ID of a role the user holds; null for any.</param>
/// <param name="Sort"><c>displayName</c>, <c>email</c> or <c>lastSignedInAt</c>, with a leading <c>-</c> for descending.</param>
public sealed record UserListQuery(string? Search, string? Status, Guid? Role, string Sort);

/// <summary>
/// The users of the current organisation, read through the tenant filter (SPEC 7.1 rule 2). Implemented in
/// Infrastructure.
/// </summary>
public interface IUsers
{
    /// <summary>
    /// The current organisation's users that match <paramref name="query"/>, in its order, skipping
    /// <paramref name="skip"/> and taking at most <paramref name="take"/>, and how many match.
    /// </summary>
    Task<(IReadOnlyList<UserResponse> Items, int Total)> ListAsync(UserListQuery query, int skip, int take, CancellationToken cancellationToken);

    /// <summary>The current organisation's user with <paramref name="id"/>; null when it has none.</summary>
    Task<UserResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
}
