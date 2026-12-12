namespace FleetCheck.Application.Users;

/// <summary>A user of the signed-in user's organisation, as the users endpoints return it (FR-U1).</summary>
/// <param name="Status"><c>active</c> or <c>disabled</c>.</param>
/// <param name="Roles">The user's roles, by name.</param>
/// <param name="IsShared">A shared account (FR-A4), whose credentials are public: only the Super Admin may change it.</param>
/// <param name="MustChangePassword">Still on a temporary password (FR-A1).</param>
/// <param name="LastSignedInAt">Null until the first sign-in.</param>
/// <param name="DisabledAt">Null while active.</param>
/// <param name="RowVersion">The row's version; a write sends back the one it read, and a stale one gets 409.</param>
public sealed record UserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    string? Phone,
    string? JobTitle,
    string Status,
    IReadOnlyList<UserRoleResponse> Roles,
    bool IsShared,
    bool MustChangePassword,
    DateTimeOffset? LastSignedInAt,
    DateTimeOffset? DisabledAt,
    uint RowVersion);

/// <summary>A role a user holds.</summary>
/// <param name="Name">The organisation's own name for it.</param>
public sealed record UserRoleResponse(Guid Id, string Code, string Name);

/// <summary>The answer to create and reset password: the user and their temporary password, shown once (FR-U1).</summary>
public sealed record UserWithPasswordResponse(UserResponse User, string TemporaryPassword);
