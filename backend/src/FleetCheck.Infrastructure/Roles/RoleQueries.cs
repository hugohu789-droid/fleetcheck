using FleetCheck.Application.Roles;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Roles;

/// <summary>The current organisation's roles. Every table read here but the catalogue and the templates is tenant-owned (SPEC 7.1 rule 2).</summary>
internal sealed class RoleQueries(FleetCheckDbContext db) : IRoles
{
    public Task<IReadOnlyList<RoleResponse>> ListAsync(CancellationToken cancellationToken) => ReadAsync(db.Set<OrganisationRole>(), cancellationToken);

    public async Task<RoleResponse?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        (await ReadAsync(db.Set<OrganisationRole>().Where(r => r.Id == id), cancellationToken)).SingleOrDefault();

    public Task<Guid> OrganisationAdminIdAsync(CancellationToken cancellationToken) =>
        db.Set<OrganisationRole>().Where(r => r.Code == Role.OrganisationAdminCode).Select(r => r.Id).SingleAsync(cancellationToken);

    private async Task<IReadOnlyList<RoleResponse>> ReadAsync(IQueryable<OrganisationRole> roles, CancellationToken cancellationToken)
    {
        var rows = await roles.AsNoTracking()
            .Select(r => new
            {
                Role = r,
                TemplateCode = db.Set<Role>().Where(t => t.Id == r.TemplateRoleId).Select(t => t.Code).SingleOrDefault(),
                ActiveUsers = db.Set<UserRole>()
                    .Where(held => held.OrganisationRoleId == r.Id)
                    .Join(db.Set<AppUser>(), held => held.AppUserId, u => u.Id, (_, u) => u)
                    .Count(u => u.Status == UserStatus.Active),
                Version = EF.Property<uint>(r, AuditColumns.RowVersion),
            })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(r => r.Role.Id).ToList();
        var grants = (await db.Set<OrganisationRolePermission>()
                .AsNoTracking()
                .Where(g => ids.Contains(g.OrganisationRoleId))
                .Join(db.Set<Permission>(), g => g.PermissionId, p => p.Id, (g, p) => new { g.OrganisationRoleId, p.Code })
                .ToListAsync(cancellationToken))
            .ToLookup(g => g.OrganisationRoleId, g => g.Code);
        var shared = await db.HasSharedAccountsAsync(cancellationToken);

        return
        [
            .. rows
                .OrderBy(r => r.Role.TemplateRoleId is null)
                .ThenBy(r => r.Role.Name, StringComparer.OrdinalIgnoreCase)
                .Select(r => new RoleResponse(
                    r.Role.Id,
                    r.Role.Code,
                    r.Role.Name,
                    r.TemplateCode,
                    ApiCodes.Of(r.Role.VehicleScope),
                    ApiCodes.Of(r.Role.Status),
                    r.Role.IsProtected,
                    IsLocked: shared && r.Role.TemplateRoleId is not null,
                    r.ActiveUsers,
                    [.. grants[r.Role.Id].Order(StringComparer.Ordinal)],
                    r.Version)),
        ];
    }
}

internal static class SharedOrganisation
{
    /// <summary>Whether the current organisation has shared accounts (FR-A4), whose password is public.</summary>
    public static Task<bool> HasSharedAccountsAsync(this FleetCheckDbContext db, CancellationToken cancellationToken) =>
        db.Set<AppUser>().AnyAsync(u => u.IsDemo, cancellationToken);
}
