namespace FleetCheck.Application.Users;

/// <summary>Use case for <c>PUT /api/users/{id}</c>: rename a user of the signed-in Org Admin's organisation (FR-U1, FR-U2).</summary>
public sealed class UpdateUser(IUserUpdates updates, GetUser getUser)
{
    public async Task<UserResponse> ExecuteAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        // The validator has checked both are present.
        await updates.RenameAsync(id, request.DisplayName!, request.RowVersion!.Value, cancellationToken);
        return await getUser.ExecuteAsync(id, cancellationToken);
    }
}
