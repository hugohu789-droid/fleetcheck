using FleetCheck.Domain.Authorization;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Roles;

/// <summary>Gives a new organisation its own copies of the role templates (specs/roles-and-permissions.md, 3.4).</summary>
public static class RoleCopies
{
    /// <summary>
    /// Adds a copy of every template, as it is now, with its permissions and the link to it. Call inside the new
    /// organisation's tenant scope; the caller saves. Returns the copies by code.
    /// </summary>
    public static async Task<Dictionary<string, OrganisationRole>> CopyRoleTemplatesAsync(this FleetCheckDbContext db, CancellationToken cancellationToken)
    {
        var templates = await db.Set<Role>().AsNoTracking().Where(r => r.Scope == RoleScope.Organisation).ToListAsync(cancellationToken);
        var ids = templates.Select(t => t.Id).ToList();
        var grants = await db.Set<RolePermission>().AsNoTracking().Where(g => ids.Contains(g.RoleId)).ToListAsync(cancellationToken);
        var copies = new Dictionary<string, OrganisationRole>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            var copy = OrganisationRole.CopyOf(template);
            db.Add(copy); // Gives the copy its ID.
            db.AddRange(grants.Where(g => g.RoleId == template.Id).Select(g => new OrganisationRolePermission(copy.Id, g.PermissionId)));
            copies.Add(copy.Code, copy);
        }

        return copies;
    }
}
