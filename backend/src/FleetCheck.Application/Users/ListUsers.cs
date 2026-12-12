using FleetCheck.Application.Common;

namespace FleetCheck.Application.Users;

/// <summary>Use case for <c>GET /api/users</c>: one page of the signed-in Org Admin's organisation's users (FR-U1, FR-U2).</summary>
public sealed class ListUsers(IUsers users)
{
    public async Task<PagedResponse<UserResponse>> ExecuteAsync(ListUsersRequest request, CancellationToken cancellationToken)
    {
        // The validator keeps (Page - 1) * PageSize within an int.
        var query = new UserListQuery(request.Search, request.Status, request.Role, request.Sort ?? "displayName");
        var (items, total) = await users.ListAsync(query, (request.Page - 1) * request.PageSize, request.PageSize, cancellationToken);
        return new PagedResponse<UserResponse>(items, total, request.Page, request.PageSize);
    }
}
