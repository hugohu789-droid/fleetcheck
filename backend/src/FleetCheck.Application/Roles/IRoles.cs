using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;

namespace FleetCheck.Application.Roles;

/// <summary>The current organisation's roles, through the tenant filter (SPEC 7.1 rule 2). Implemented in Infrastructure.</summary>
public interface IRoles
{
    /// <summary>Every role: the templates' copies first, then the organisation's own, each by name.</summary>
    Task<IReadOnlyList<RoleResponse>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The role with <paramref name="id"/>; null when the current organisation has none.</summary>
    Task<RoleResponse?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The current organisation's Organisation Admin role, which every organisation has.</summary>
    Task<Guid> OrganisationAdminIdAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Changes to the current organisation's roles, through the tenant filter. Implemented in Infrastructure. Every write locks
/// the organisation's row first, as do the writes that give a role to a user, so a role is never disabled while it is
/// being given and two roles never get the same name.
/// </summary>
/// <remarks>
/// Another organisation's role, like a made-up ID, is <see cref="NotFoundException"/>; a stale version is
/// <see cref="ConflictException"/>; a scope or permission the role may not have (<see cref="Authorization.RolePermissionRules"/>) or
/// a name already used is <see cref="FieldInvalidException"/>; a template's copy in a shared test organisation is
/// <see cref="Domain.Users.DemoAccountRestrictedException"/>.
/// </remarks>
public interface IRoleUpdates
{
    /// <summary>Creates a role of the organisation's own; returns its ID.</summary>
    Task<Guid> CreateAsync(string name, VehicleScope vehicleScope, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken);

    Task UpdateAsync(Guid id, string name, VehicleScope vehicleScope, IReadOnlyCollection<string> permissions, uint rowVersion, CancellationToken cancellationToken);

    /// <exception cref="ProtectedRoleException">The Organisation Admin role.</exception>
    /// <exception cref="RoleInUseException">An active user holds the role.</exception>
    Task DisableAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);

    Task EnableAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);
}

/// <summary>The platform's role templates (the Super Admin). Implemented in Infrastructure.</summary>
public interface IRoleTemplates
{
    Task<IReadOnlyList<RoleTemplateResponse>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The template; null when there is none with the ID, the platform role's included.</summary>
    Task<RoleTemplateResponse?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Changes the template only: organisations keep the copies they have (3.4). Refusals as for <see cref="IRoleUpdates"/>.</summary>
    Task UpdateAsync(Guid id, string name, VehicleScope vehicleScope, IReadOnlyCollection<string> permissions, uint rowVersion, CancellationToken cancellationToken);
}

/// <summary>Disabling a role an active user holds (specs/roles-and-permissions.md, 3.5): 409 problem details with its own type.</summary>
public sealed class RoleInUseException() : Exception("An active user has this role. Give them another role first.");

/// <summary>Disabling the Organisation Admin role: 400 problem details with its own type.</summary>
public sealed class ProtectedRoleException() : Exception("The Organisation Admin role cannot be disabled.");
