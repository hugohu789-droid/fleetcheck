namespace FleetCheck.Application.Users;

/// <summary>The body of <c>PUT /api/users/{id}</c>: the user's new name, and the row version the caller read.</summary>
/// <param name="DisplayName">Trimmed; 1 to 200 characters.</param>
/// <param name="RowVersion">From <see cref="UserResponse.RowVersion"/>; required.</param>
public sealed record UpdateUserRequest(string? DisplayName, uint? RowVersion);
