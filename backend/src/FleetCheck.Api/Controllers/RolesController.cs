using FleetCheck.Application.Authorization;
using FleetCheck.Application.Roles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Api.Controllers;

/// <summary>
/// The roles of the signed-in user's own organisation (specs/roles-and-permissions.md, 3.5). The organisation is the
/// token's (SPEC 7.1 rule 1); another organisation's role is 404.
/// </summary>
[ApiController]
[Route("api/roles")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class RolesController(
    ListRoles listRoles,
    GetRole getRole,
    CreateRole createRole,
    UpdateRole updateRole,
    DisableRole disableRole,
    EnableRole enableRole) : ControllerBase
{
    /// <summary>Every role of the organisation, not paged: there is a handful.</summary>
    [Authorize(Policy = Permissions.RoleRead)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RoleResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await listRoles.ExecuteAsync(cancellationToken));

    /// <summary>One role.</summary>
    [Authorize(Policy = Permissions.RoleRead)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<RoleResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await getRole.ExecuteAsync(id, cancellationToken));

    /// <summary>Make a role of the organisation's own; 400 for a permission it may not hold, or a name already used.</summary>
    [Authorize(Policy = Permissions.RoleWrite)]
    [HttpPost]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<RoleResponse>> Create(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var created = await createRole.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>
    /// Change a role's name and permissions; its holders get them at their next refresh. 409 for a stale version, 403 for
    /// a built-in role of a shared test organisation.
    /// </summary>
    [Authorize(Policy = Permissions.RoleWrite)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<RoleResponse>> Update(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken) =>
        Ok(await updateRole.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Disable a role, so it cannot be given; 409 while an active user holds it, 400 for the Organisation Admin role.</summary>
    [Authorize(Policy = Permissions.RoleWrite)]
    [HttpPost("{id:guid}/disable")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<RoleResponse>> Disable(Guid id, RoleVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await disableRole.ExecuteAsync(id, request, cancellationToken));

    /// <summary>Let a disabled role be given again.</summary>
    [Authorize(Policy = Permissions.RoleWrite)]
    [HttpPost("{id:guid}/enable")]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<RoleResponse>> Enable(Guid id, RoleVersionRequest request, CancellationToken cancellationToken) =>
        Ok(await enableRole.ExecuteAsync(id, request, cancellationToken));
}

/// <summary>
/// The role templates, for the Super Admin (specs/roles-and-permissions.md, 3.4). A change reaches only organisations
/// created later; templates are neither added nor removed here.
/// </summary>
[ApiController]
[Route("api/platform/role-templates")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class PlatformRoleTemplatesController(ManageRoleTemplates templates) : ControllerBase
{
    /// <summary>Every template, not paged.</summary>
    [Authorize(Policy = Permissions.RoleTemplateManage)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RoleTemplateResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleTemplateResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await templates.ListAsync(cancellationToken));

    /// <summary>One template.</summary>
    [Authorize(Policy = Permissions.RoleTemplateManage)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<RoleTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<RoleTemplateResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await templates.GetAsync(id, cancellationToken));

    /// <summary>Change a template's name and permissions; 409 for a stale version.</summary>
    [Authorize(Policy = Permissions.RoleTemplateManage)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<RoleTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<RoleTemplateResponse>> Update(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken) =>
        Ok(await templates.UpdateAsync(id, request, cancellationToken));
}

/// <summary>The permission catalogue (specs/roles-and-permissions.md, 3.4).</summary>
[ApiController]
[Route("api/permissions")]
[Produces("application/json")]
public sealed class PermissionsController : ControllerBase
{
    /// <summary>Every permission, by menu. Any signed-in user: it is the same for everyone and holds no organisation's data.</summary>
    [Authorize]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PermissionMenuResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public ActionResult<IReadOnlyList<PermissionMenuResponse>> List() => Ok(GetPermissions.Execute());
}
