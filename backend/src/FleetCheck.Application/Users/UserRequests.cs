namespace FleetCheck.Application.Users;

/// <summary>The fields an Org Admin sets on a user (FR-U1), on create and on edit.</summary>
public interface IUserFields
{
    /// <summary>Trimmed; 1 to 200 characters.</summary>
    string? DisplayName { get; }

    /// <summary>Optional; blank is none; at most 30 characters.</summary>
    string? Phone { get; }

    /// <summary>Optional; blank is none; at most 100 characters.</summary>
    string? JobTitle { get; }

    /// <summary>
    /// At least one ID of the organisation's own active roles (FR-U2); any other ID is refused, whatever it is.
    /// Required on create; on edit, left out keeps the user's roles.
    /// </summary>
    IReadOnlyList<Guid>? Roles { get; }
}

/// <summary>The body of <c>POST /api/users</c>.</summary>
/// <param name="Email">Trimmed and lower-cased; unique across every organisation and the platform users (3.2).</param>
public sealed record CreateUserRequest(string? Email, string? DisplayName, string? Phone, string? JobTitle, IReadOnlyList<Guid>? Roles)
    : IUserFields;

/// <summary>The body of <c>PUT /api/users/{id}</c>: the user's fields and roles, and the row version the caller read.</summary>
/// <param name="RowVersion">From <see cref="UserResponse.RowVersion"/>; required.</param>
public sealed record UpdateUserRequest(string? DisplayName, string? Phone, string? JobTitle, IReadOnlyList<Guid>? Roles, uint? RowVersion)
    : IUserFields;

/// <summary>The body of disable, enable and reset password: the row version the caller read.</summary>
public sealed record UserVersionRequest(uint? RowVersion);
