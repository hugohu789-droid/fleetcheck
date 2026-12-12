using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;

namespace FleetCheck.Application.Organisations;

// The Super Admin's organisation use cases (FR-T1, FR-T5; specs/organisations-and-subscriptions.md, Organisations).
// The organisation ID comes from the route: these are the platform endpoints of SPEC 7.1 rule 1's exception.

/// <summary>Reads organisations for the Super Admin. Implemented in Infrastructure.</summary>
public interface IOrganisations
{
    /// <param name="allUsers">Every organisation's users, from <see cref="IPlatformQuery"/>, to count the active ones.</param>
    Task<(IReadOnlyList<OrganisationSummaryResponse> Items, int Total)> ListAsync(
        ListOrganisationsRequest request, IQueryable<AppUser> allUsers, CancellationToken cancellationToken);

    /// <returns>Null when no organisation has the ID.</returns>
    Task<OrganisationResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Writes organisations for the Super Admin. Implemented in Infrastructure.</summary>
public interface IOrganisationUpdates
{
    /// <summary>Creates the organisation in trial and its first Org Admin, in one transaction (FR-T5).</summary>
    /// <exception cref="FieldInvalidException"><c>firstAdmin.email</c> is already used.</exception>
    Task<(Guid OrganisationId, FirstAdminResponse FirstAdmin)> CreateAsync(CreateOrganisationRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No organisation has the ID.</exception>
    /// <exception cref="ConflictException">The organisation changed since the version sent.</exception>
    Task UpdateAsync(Guid id, UpdateOrganisationRequest request, CancellationToken cancellationToken);

    /// <summary>Sets the status; suspending or cancelling revokes the users' refresh tokens in the same transaction (FR-T1).</summary>
    /// <exception cref="NotFoundException">No organisation has the ID.</exception>
    /// <exception cref="ConflictException">The organisation changed since the version sent.</exception>
    /// <exception cref="FieldInvalidException"><c>status</c> is the one it already has.</exception>
    Task ChangeStatusAsync(Guid id, ChangeOrganisationStatusRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Use case for <c>GET /api/platform/organisations</c>. The active user counts read every organisation's users, so
/// this handler takes <see cref="IPlatformQuery"/> (SPEC 7.1 rule 2), reached only from the Super Admin's endpoint.
/// </summary>
public sealed class ListOrganisations(IOrganisations organisations, IPlatformQuery platform)
{
    // Not async itself: an async method's state machine keeps a reference to this handler, and Architecture.Tests
    // (PlatformQueryCallerTests) allows only controllers to hold one. The awaiting is done by a static method.
    public Task<PagedResponse<OrganisationSummaryResponse>> ExecuteAsync(ListOrganisationsRequest request, CancellationToken cancellationToken)
    {
        var allUsers = platform.AllTenants<AppUser>("Active user count of each organisation on the Super Admin's organisations list");
        return PageAsync(organisations.ListAsync(request, allUsers, cancellationToken), request);
    }

    private static async Task<PagedResponse<OrganisationSummaryResponse>> PageAsync(
        Task<(IReadOnlyList<OrganisationSummaryResponse> Items, int Total)> listing, ListOrganisationsRequest request)
    {
        var (items, total) = await listing;
        return new PagedResponse<OrganisationSummaryResponse>(items, total, request.Page, request.PageSize);
    }
}

/// <summary>Use case for <c>GET /api/platform/organisations/{organisationId}</c>.</summary>
public sealed class GetOrganisation(IOrganisations organisations)
{
    /// <exception cref="NotFoundException">No organisation has the ID.</exception>
    public async Task<OrganisationResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken) =>
        await organisations.FindAsync(id, cancellationToken) ?? throw new NotFoundException("Organisation", id);
}

/// <summary>Use case for <c>POST /api/platform/organisations</c> (FR-T5).</summary>
public sealed class CreateOrganisation(IOrganisationUpdates updates, GetOrganisation getOrganisation)
{
    public async Task<CreatedOrganisationResponse> ExecuteAsync(CreateOrganisationRequest request, CancellationToken cancellationToken)
    {
        var (id, firstAdmin) = await updates.CreateAsync(request, cancellationToken);
        return new CreatedOrganisationResponse(await getOrganisation.ExecuteAsync(id, cancellationToken), firstAdmin);
    }
}

/// <summary>Use case for <c>PUT /api/platform/organisations/{organisationId}</c>.</summary>
public sealed class UpdateOrganisation(IOrganisationUpdates updates, GetOrganisation getOrganisation)
{
    public async Task<OrganisationResponse> ExecuteAsync(Guid id, UpdateOrganisationRequest request, CancellationToken cancellationToken)
    {
        await updates.UpdateAsync(id, request, cancellationToken);
        return await getOrganisation.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/platform/organisations/{organisationId}/status</c> (FR-T1).</summary>
public sealed class ChangeOrganisationStatus(IOrganisationUpdates updates, GetOrganisation getOrganisation)
{
    public async Task<OrganisationResponse> ExecuteAsync(Guid id, ChangeOrganisationStatusRequest request, CancellationToken cancellationToken)
    {
        await updates.ChangeStatusAsync(id, request, cancellationToken);
        return await getOrganisation.ExecuteAsync(id, cancellationToken);
    }
}
