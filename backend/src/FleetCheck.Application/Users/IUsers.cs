namespace FleetCheck.Application.Users;

/// <summary>
/// The users of the current organisation, read through the tenant filter (SPEC 7.1 rule 2). Implemented in
/// Infrastructure.
/// </summary>
public interface IUsers
{
    /// <summary>
    /// The current organisation's users in display name, email and ID order, skipping <paramref name="skip"/> and
    /// taking at most <paramref name="take"/>, and how many users the organisation has.
    /// </summary>
    Task<(IReadOnlyList<UserResponse> Items, int Total)> ListAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>The current organisation's user with <paramref name="id"/>; null when it has none.</summary>
    Task<UserResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
}
