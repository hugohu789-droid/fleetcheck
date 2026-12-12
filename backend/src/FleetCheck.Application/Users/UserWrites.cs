using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;

namespace FleetCheck.Application.Users;

/// <summary>
/// Who is making a change: the signed-in Org Admin, or the Super Admin through a platform endpoint. Their ID, and
/// whether theirs is a shared account of the organisation (FR-A4), which the Super Admin's never is.
/// </summary>
public sealed class UserActor(ICurrentUser currentUser, ICurrentTenant currentTenant, IUserAccounts accounts)
{
    public Guid Id => currentUser.UserId ?? throw new AuthenticationFailedException(AuthenticationFailedException.SessionInvalid);

    /// <summary>A shared Org Admin, whose password is public: may only set emails on the test domain (FR-A4).</summary>
    public async Task<bool> IsSharedAsync(CancellationToken cancellationToken) =>
        (await accounts.FindAsync(Id, currentTenant.TenantId, cancellationToken))?.IsDemo ?? false;
}

/// <summary>Use case for <c>POST /api/users</c> (FR-U1, FR-U3, FR-A4).</summary>
public sealed class CreateUser(IUserUpdates updates, GetUser getUser, UserActor actor)
{
    public async Task<UserWithPasswordResponse> ExecuteAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email!.Trim().ToLowerInvariant(); // Required by the validator.

        // Before the uniqueness check, which comes in the update (specs/users.md, an email already used): a shared Org
        // Admin's off-domain email gets the same answer whether or not it is used anywhere, so the public, who can
        // sign in as one, cannot probe for real emails.
        if (await actor.IsSharedAsync(cancellationToken) && !email.EndsWith($"@{DemoAccounts.Domain}", StringComparison.Ordinal))
        {
            throw new FieldInvalidException(nameof(CreateUserRequest.Email), $"A shared account can only add emails ending @{DemoAccounts.Domain}.");
        }

        var (id, password) = await updates.CreateAsync(
            new NewUser(email, request.DisplayName!.Trim(), Clean(request.Phone), Clean(request.JobTitle), [.. request.Roles!.Distinct()]),
            cancellationToken);
        return new UserWithPasswordResponse(await getUser.ExecuteAsync(id, cancellationToken), password);
    }

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Use case for <c>PUT /api/users/{id}</c>: the user's fields and roles (FR-U1, FR-U2).</summary>
public sealed class UpdateUser(IUserUpdates updates, GetUser getUser, UserActor actor)
{
    public async Task<UserResponse> ExecuteAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        // The validator has checked every field is present and valid.
        var changes = new UserChanges(request.DisplayName!.Trim(), CreateUser.Clean(request.Phone), CreateUser.Clean(request.JobTitle), request.Roles?.Distinct().ToList());
        await updates.UpdateAsync(id, changes, request.RowVersion!.Value, actor.Id, cancellationToken);
        return await getUser.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/users/{id}/disable</c> (FR-U1): never oneself, never the last active Org Admin.</summary>
public sealed class DisableUser(IUserUpdates updates, GetUser getUser, UserActor actor)
{
    public async Task<UserResponse> ExecuteAsync(Guid id, UserVersionRequest request, CancellationToken cancellationToken)
    {
        if (id == actor.Id)
        {
            throw SelfChangeException.Disable();
        }

        await updates.DisableAsync(id, request.RowVersion!.Value, actor.Id, cancellationToken);
        return await getUser.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/users/{id}/enable</c> (FR-U1).</summary>
public sealed class EnableUser(IUserUpdates updates, GetUser getUser)
{
    public async Task<UserResponse> ExecuteAsync(Guid id, UserVersionRequest request, CancellationToken cancellationToken)
    {
        await updates.EnableAsync(id, request.RowVersion!.Value, cancellationToken);
        return await getUser.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/users/{id}/reset-password</c> (FR-U1): a new temporary password, shown once.</summary>
public sealed class ResetUserPassword(IUserUpdates updates, GetUser getUser, UserActor actor)
{
    public async Task<UserWithPasswordResponse> ExecuteAsync(Guid id, UserVersionRequest request, CancellationToken cancellationToken)
    {
        if (id == actor.Id)
        {
            throw SelfChangeException.ResetPassword();
        }

        var password = await updates.ResetPasswordAsync(id, request.RowVersion!.Value, cancellationToken);
        return new UserWithPasswordResponse(await getUser.ExecuteAsync(id, cancellationToken), password);
    }
}
