using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;

namespace FleetCheck.Application.Roles;

/// <summary>Use case for <c>GET /api/permissions</c>: the catalogue by menu. The same for everyone, and no organisation's data.</summary>
public static class GetPermissions
{
    private static readonly IReadOnlyList<PermissionMenuResponse> _menus =
    [
        .. Permissions.All.GroupBy(p => p.Menu).Select(menu => new PermissionMenuResponse(
            menu.Key,
            [.. menu.Select(p => new PermissionResponse(
                p.Code,
                p.Description,
                p.Scope == RoleScope.Organisation ? "organisation" : "platform",
                p.Requires,
                RolePermissionRules.IsAdminOnly(p.Code),
                RolePermissionRules.NeedsAllVehicles(p.Code)))])),
    ];

    public static IReadOnlyList<PermissionMenuResponse> Execute() => _menus;
}

/// <summary>Use case for <c>GET /api/roles</c>.</summary>
public sealed class ListRoles(IRoles roles)
{
    public Task<IReadOnlyList<RoleResponse>> ExecuteAsync(CancellationToken cancellationToken) => roles.ListAsync(cancellationToken);
}

/// <summary>Use case for <c>GET /api/roles/{id}</c>.</summary>
public sealed class GetRole(IRoles roles)
{
    /// <exception cref="NotFoundException">No such role in the current organisation (SPEC 7.1 rule 7).</exception>
    public async Task<RoleResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken) =>
        await roles.FindAsync(id, cancellationToken) ?? throw new NotFoundException("Role", id);
}

/// <summary>Use case for <c>POST /api/roles</c>.</summary>
public sealed class CreateRole(IRoleUpdates updates, GetRole getRole)
{
    public async Task<RoleResponse> ExecuteAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        // The validator has checked every field is present and valid.
        var id = await updates.CreateAsync(request.Name!.Trim(), Scope(request), Codes(request), cancellationToken);
        return await getRole.ExecuteAsync(id, cancellationToken);
    }

    internal static HashSet<string> Codes(IRoleFields request) => request.Permissions!.ToHashSet(StringComparer.Ordinal); // As above.

    internal static VehicleScope Scope(IRoleFields request) => ApiCodes.Parse<VehicleScope>(request.VehicleScope)!.Value; // As above.
}

/// <summary>Use case for <c>PUT /api/roles/{id}</c>.</summary>
public sealed class UpdateRole(IRoleUpdates updates, GetRole getRole)
{
    public async Task<RoleResponse> ExecuteAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        // The validator has checked every field is present and valid.
        await updates.UpdateAsync(
            id, request.Name!.Trim(), CreateRole.Scope(request), CreateRole.Codes(request), request.RowVersion!.Value, cancellationToken);
        return await getRole.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/roles/{id}/disable</c>.</summary>
public sealed class DisableRole(IRoleUpdates updates, GetRole getRole)
{
    public async Task<RoleResponse> ExecuteAsync(Guid id, RoleVersionRequest request, CancellationToken cancellationToken)
    {
        await updates.DisableAsync(id, request.RowVersion!.Value, cancellationToken); // Required by the validator.
        return await getRole.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/roles/{id}/enable</c>.</summary>
public sealed class EnableRole(IRoleUpdates updates, GetRole getRole)
{
    public async Task<RoleResponse> ExecuteAsync(Guid id, RoleVersionRequest request, CancellationToken cancellationToken)
    {
        await updates.EnableAsync(id, request.RowVersion!.Value, cancellationToken); // Required by the validator.
        return await getRole.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use cases for <c>/api/platform/role-templates</c> (the Super Admin).</summary>
public sealed class ManageRoleTemplates(IRoleTemplates templates)
{
    public Task<IReadOnlyList<RoleTemplateResponse>> ListAsync(CancellationToken cancellationToken) => templates.ListAsync(cancellationToken);

    /// <exception cref="NotFoundException">No such template.</exception>
    public async Task<RoleTemplateResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await templates.FindAsync(id, cancellationToken) ?? throw new NotFoundException("Role template", id);

    public async Task<RoleTemplateResponse> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        // The validator has checked every field is present and valid.
        await templates.UpdateAsync(
            id, request.Name!.Trim(), CreateRole.Scope(request), CreateRole.Codes(request), request.RowVersion!.Value, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }
}
