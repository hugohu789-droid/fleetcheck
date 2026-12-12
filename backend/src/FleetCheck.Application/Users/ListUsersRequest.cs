namespace FleetCheck.Application.Users;

/// <summary>The query of <c>GET /api/users</c>: which of the organisation's users, in what order, which page.</summary>
public sealed record ListUsersRequest
{
    /// <summary>
    /// SPEC 8.3 lists a "default page size" system parameter, which does not exist yet; until it does, this is
    /// the default.
    /// </summary>
    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    /// <summary>The page number, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Users per page, 1 to 100.</summary>
    public int PageSize { get; init; } = DefaultPageSize;

    /// <summary>Part of the name or email, any case; at most 200 characters.</summary>
    public string? Search { get; init; }

    /// <summary><c>active</c> or <c>disabled</c>.</summary>
    public string? Status { get; init; }

    /// <summary>The ID of one of the organisation's roles, which the users hold.</summary>
    public Guid? Role { get; init; }

    /// <summary><c>displayName</c> (default), <c>email</c> or <c>lastSignedInAt</c>; a leading <c>-</c> for descending.</summary>
    public string? Sort { get; init; }

    public static readonly IReadOnlyList<string> SortFields = ["displayName", "email", "lastSignedInAt"];
}
