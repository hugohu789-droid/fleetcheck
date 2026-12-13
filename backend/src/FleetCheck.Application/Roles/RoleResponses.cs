namespace FleetCheck.Application.Roles;

/// <summary>One menu of the permission catalogue and what can be done on it (<c>GET /api/permissions</c>).</summary>
/// <param name="Key">The menu's key, as the front end's menu names it, e.g. <c>vehicles</c>.</param>
public sealed record PermissionMenuResponse(string Key, IReadOnlyList<PermissionResponse> Functions);

/// <summary>One permission.</summary>
/// <param name="Name">What it allows, in English.</param>
/// <param name="Scope"><c>organisation</c> when an organisation's role may hold it, <c>platform</c> when only a platform role may.</param>
/// <param name="Requires">The view permission it needs; null when it needs none.</param>
/// <param name="AdminOnly">Only the Organisation Admin role may hold it: it would make any other role an Org Admin.</param>
/// <param name="NeedsAllVehicles">Not for a role whose vehicle scope is <c>assigned</c>.</param>
public sealed record PermissionResponse(string Code, string Name, string Scope, string? Requires, bool AdminOnly, bool NeedsAllVehicles);

/// <summary>One of the organisation's roles (specs/roles-and-permissions.md, 3.5).</summary>
/// <param name="TemplateCode">The template it was copied from; null for a role the organisation made.</param>
/// <param name="VehicleScope"><c>all</c>, or <c>assigned</c> for only the vehicles assigned to the user's driver.</param>
/// <param name="Status"><c>active</c> or <c>disabled</c>.</param>
/// <param name="IsProtected">The Organisation Admin role: never disabled, and it keeps its users and roles permissions.</param>
/// <param name="IsLocked">Cannot be changed here: a template's copy in a shared test organisation (FR-A4).</param>
/// <param name="ActiveUserCount">How many active users hold it; it can be disabled only when none does.</param>
/// <param name="Permissions">Permission codes, sorted.</param>
/// <param name="RowVersion">A write sends back the one it read, and a stale one gets 409.</param>
public sealed record RoleResponse(
    Guid Id,
    string Code,
    string Name,
    string? TemplateCode,
    string VehicleScope,
    string Status,
    bool IsProtected,
    bool IsLocked,
    int ActiveUserCount,
    IReadOnlyList<string> Permissions,
    uint RowVersion);

/// <summary>A role template, copied into each organisation created later (specs/roles-and-permissions.md, 3.4).</summary>
/// <param name="VehicleScope"><c>all</c> or <c>assigned</c>.</param>
/// <param name="IsProtected">The Organisation Admin template: it keeps its users and roles permissions.</param>
/// <param name="Permissions">Permission codes, sorted.</param>
public sealed record RoleTemplateResponse(
    Guid Id, string Code, string Name, string VehicleScope, bool IsProtected, IReadOnlyList<string> Permissions, uint RowVersion);
