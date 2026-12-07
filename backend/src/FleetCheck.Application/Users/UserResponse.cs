namespace FleetCheck.Application.Users;

/// <summary>A user of the signed-in user's organisation, as the users endpoints return it (FR-U1).</summary>
/// <param name="Status"><c>Active</c> or <c>Disabled</c>.</param>
/// <param name="Roles">The user's role codes, sorted.</param>
/// <param name="IsDemo">One of the seeded demo accounts, whose credentials are public (FR-A4).</param>
/// <param name="RowVersion">The row's version; a rename sends back the one it read, and a stale one gets 409.</param>
public sealed record UserResponse(Guid Id, string Email, string DisplayName, string Status, IReadOnlyList<string> Roles, bool IsDemo, uint RowVersion);
