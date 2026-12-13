using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Roles;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Roles;

/// <summary>The role templates: the <c>role</c> rows of organisation scope. Platform data, so no tenant filter; the platform role is never found here.</summary>
internal sealed partial class RoleTemplates(FleetCheckDbContext db, ILogger<RoleTemplates> logger) : IRoleTemplates
{
    private IQueryable<Role> Templates => db.Set<Role>().Where(r => r.Scope == RoleScope.Organisation);

    public Task<IReadOnlyList<RoleTemplateResponse>> ListAsync(CancellationToken cancellationToken) => ReadAsync(Templates, cancellationToken);

    public async Task<RoleTemplateResponse?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await ReadAsync(Templates.Where(r => r.Id == id), cancellationToken)).SingleOrDefault();

    public async Task UpdateAsync(
        Guid id, string name, VehicleScope vehicleScope, IReadOnlyCollection<string> permissions, uint rowVersion, CancellationToken cancellationToken)
    {
        var template = await Templates.SingleOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("Role template", id);
        if (db.Entry(template).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion)
        {
            throw new ConflictException("Role template", id);
        }

        RolePermissionRules.EnsureAllowed(permissions, vehicleScope, template.Code == Role.OrganisationAdminCode);

        // Two Super Admins renaming two templates to one name at the same moment could both pass: harmless, as only the
        // names shown to people are then alike, and the codes tell the templates apart.
        var names = await Templates.Where(r => r.Id != id).Select(r => r.Name).ToListAsync(cancellationToken);
        if (names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new FieldInvalidException(nameof(IRoleFields.Name), "Another template has this name.");
        }

        template.Rename(name);
        template.ChangeVehicleScope(vehicleScope);
        var current = await db.Set<RolePermission>().Where(g => g.RoleId == id).ToListAsync(cancellationToken);
        var wanted = await db.Set<Permission>().Where(p => permissions.Contains(p.Code)).Select(p => p.Id).ToListAsync(cancellationToken);
        db.RemoveRange(current.Where(g => !wanted.Contains(g.PermissionId)));
        db.AddRange(wanted.Where(p => current.All(g => g.PermissionId != p)).Select(p => new RolePermission(id, p)));

        // Always written, so the version moves when only the permissions change, and a write that committed since the
        // read above makes this one fail instead of mixing the two sets.
        db.Entry(template).State = EntityState.Modified;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Role template", id);
        }

        LogUpdated(logger, id);
    }

    private async Task<IReadOnlyList<RoleTemplateResponse>> ReadAsync(IQueryable<Role> templates, CancellationToken cancellationToken)
    {
        var rows = await templates.AsNoTracking()
            .Select(r => new { r.Id, r.Code, r.Name, r.VehicleScope, Version = EF.Property<uint>(r, AuditColumns.RowVersion) })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(r => r.Id).ToList();
        var grants = (await db.Set<RolePermission>()
                .AsNoTracking()
                .Where(g => ids.Contains(g.RoleId))
                .Join(db.Set<Permission>(), g => g.PermissionId, p => p.Id, (g, p) => new { g.RoleId, p.Code })
                .ToListAsync(cancellationToken))
            .ToLookup(g => g.RoleId, g => g.Code);

        return
        [
            .. rows.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(r => new RoleTemplateResponse(
                    r.Id,
                    r.Code,
                    r.Name,
                    ApiCodes.Of(r.VehicleScope),
                    r.Code == Role.OrganisationAdminCode,
                    [.. grants[r.Id].Order(StringComparer.Ordinal)],
                    r.Version)),
        ];
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Role template {RoleId} updated")]
    private static partial void LogUpdated(ILogger logger, Guid roleId);
}
