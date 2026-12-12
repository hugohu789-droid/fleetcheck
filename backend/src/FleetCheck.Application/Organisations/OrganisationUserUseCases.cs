using FleetCheck.Application.Common;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Users;
using FluentValidation;

namespace FleetCheck.Application.Organisations;

// The Super Admin's use cases for one organisation's users (specs/users.md, An organisation's users): the Org Admin's
// own use cases, run inside the organisation the route names (SPEC 7.1 rule 1, exception). The signed-in user is a
// platform user, never one of the organisation's, so the rules about oneself and about a shared Org Admin's emails
// do not arise.

/// <summary>
/// The body of <c>POST /api/platform/organisations/{organisationId}/users</c>: always an Org Admin, so no roles.
/// </summary>
/// <param name="Email">Trimmed and lower-cased; unique across every organisation and the platform users (3.2).</param>
public sealed record AddOrganisationAdminRequest(string? Email, string? DisplayName, string? Phone, string? JobTitle) : IUserFields
{
    IReadOnlyList<Guid>? IUserFields.Roles => null;
}

public sealed class AddOrganisationAdminRequestValidator : AbstractValidator<AddOrganisationAdminRequest>
{
    public AddOrganisationAdminRequestValidator()
    {
        UserFieldRules.ApplyEmail(this, r => r.Email);
        UserFieldRules.Apply(this, rolesRequired: false);
    }
}

/// <summary>Runs work inside an organisation named by a platform route, which is looked up first (SPEC 7.1 rule 1).</summary>
public sealed class OrganisationScope(IOrganisations organisations)
{
    /// <exception cref="NotFoundException">No organisation has the ID.</exception>
    public async Task<T> RunAsync<T>(Guid organisationId, Func<Task<T>> work, CancellationToken cancellationToken)
    {
        _ = await organisations.FindAsync(organisationId, cancellationToken) ?? throw new NotFoundException("Organisation", organisationId);
        using var scope = TenantScope.For(organisationId);
        return await work();
    }
}

/// <summary>Use case for <c>GET /api/platform/organisations/{organisationId}/users</c>.</summary>
public sealed class ListOrganisationUsers(OrganisationScope scope, ListUsers listUsers)
{
    public Task<PagedResponse<UserResponse>> ExecuteAsync(Guid organisationId, ListUsersRequest request, CancellationToken cancellationToken) =>
        scope.RunAsync(organisationId, () => listUsers.ExecuteAsync(request, cancellationToken), cancellationToken);
}

/// <summary>Use case for <c>GET /api/platform/organisations/{organisationId}/users/{id}</c>.</summary>
public sealed class GetOrganisationUser(OrganisationScope scope, GetUser getUser)
{
    public Task<UserResponse> ExecuteAsync(Guid organisationId, Guid id, CancellationToken cancellationToken) =>
        scope.RunAsync(organisationId, () => getUser.ExecuteAsync(id, cancellationToken), cancellationToken);
}

/// <summary>Use case for <c>POST /api/platform/organisations/{organisationId}/users</c>: adds an Org Admin.</summary>
public sealed class AddOrganisationAdmin(OrganisationScope scope, CreateUser createUser, IRoles roles)
{
    public Task<UserWithPasswordResponse> ExecuteAsync(Guid organisationId, AddOrganisationAdminRequest request, CancellationToken cancellationToken) =>
        scope.RunAsync(
            organisationId,
            async () =>
            {
                var orgAdmin = await roles.OrganisationAdminIdAsync(cancellationToken);
                var user = new CreateUserRequest(request.Email, request.DisplayName, request.Phone, request.JobTitle, [orgAdmin]);
                return await createUser.ExecuteAsync(user, cancellationToken);
            },
            cancellationToken);
}

/// <summary>Use case for <c>POST /api/platform/organisations/{organisationId}/users/{id}/disable</c>.</summary>
public sealed class DisableOrganisationUser(OrganisationScope scope, DisableUser disableUser)
{
    public Task<UserResponse> ExecuteAsync(Guid organisationId, Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        scope.RunAsync(organisationId, () => disableUser.ExecuteAsync(id, request, cancellationToken), cancellationToken);
}

/// <summary>Use case for <c>POST /api/platform/organisations/{organisationId}/users/{id}/enable</c>.</summary>
public sealed class EnableOrganisationUser(OrganisationScope scope, EnableUser enableUser)
{
    public Task<UserResponse> ExecuteAsync(Guid organisationId, Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        scope.RunAsync(organisationId, () => enableUser.ExecuteAsync(id, request, cancellationToken), cancellationToken);
}

/// <summary>Use case for <c>POST /api/platform/organisations/{organisationId}/users/{id}/reset-password</c>.</summary>
public sealed class ResetOrganisationUserPassword(OrganisationScope scope, ResetUserPassword resetPassword)
{
    public Task<UserWithPasswordResponse> ExecuteAsync(Guid organisationId, Guid id, UserVersionRequest request, CancellationToken cancellationToken) =>
        scope.RunAsync(organisationId, () => resetPassword.ExecuteAsync(id, request, cancellationToken), cancellationToken);
}
