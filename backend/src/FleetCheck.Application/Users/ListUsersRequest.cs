namespace FleetCheck.Application.Users;

/// <summary>The query of <c>GET /api/users</c>: which page of the organisation's users.</summary>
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
}
