using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Roles;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Roles;

/// <summary>
/// The writes of the current organisation's roles. Each runs in one transaction and locks the organisation's row first
/// (<see cref="OrganisationLock"/>), as the writes of users do: what it then reads (who holds the role, which names are
/// used) cannot change before it commits.
/// </summary>
internal sealed partial class RoleUpdates(FleetCheckDbContext db, ICurrentTenant currentTenant, ILogger<RoleUpdates> logger) : IRoleUpdates
{
    public async Task<Guid> CreateAsync(string name, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        EnsureAllowed(permissions, isOrganisationAdmin: false);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockOrganisationAsync(currentTenant, cancellationToken);
        await EnsureNameFreeAsync(name, exceptId: null, cancellationToken);

        var role = OrganisationRole.Own(name, Guid.CreateVersion7());
        db.Add(role);
        var granted = await PermissionIdsAsync(permissions, cancellationToken);
        db.AddRange(granted.Select(permissionId => new OrganisationRolePermission(role.Id, permissionId)));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "created", role.Id);
        return role.Id;
    }

    public async Task UpdateAsync(Guid id, string name, IReadOnlyCollection<string> permissions, uint rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockOrganisationAsync(currentTenant, cancellationToken);
        var role = await LoadAsync(id, rowVersion, cancellationToken);
        EnsureAllowed(permissions, role.IsProtected);
        await EnsureNameFreeAsync(name, id, cancellationToken);
        role.Rename(name);

        var current = await db.Set<OrganisationRolePermission>().Where(g => g.OrganisationRoleId == id).ToListAsync(cancellationToken);
        var wanted = await PermissionIdsAsync(permissions, cancellationToken);
        var removed = current.Where(g => !wanted.Contains(g.PermissionId)).ToList();
        var added = wanted.Where(p => current.All(g => g.PermissionId != p)).ToList();
        db.RemoveRange(removed);
        db.AddRange(added.Select(p => new OrganisationRolePermission(id, p)));

        // The permissions live in their own table, so a change to them alone would not move the role's version, and a
        // second edit from the same read would overwrite this one unseen (as UserUpdates does for a user's roles).
        if (removed.Count > 0 || added.Count > 0)
        {
            db.Entry(role).State = EntityState.Modified;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "updated", id);
    }

    public async Task DisableAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockOrganisationAsync(currentTenant, cancellationToken);
        var role = await LoadAsync(id, rowVersion, cancellationToken);
        if (role.IsProtected)
        {
            throw new ProtectedRoleException();
        }

        var held = await db.Set<UserRole>()
            .Where(r => r.OrganisationRoleId == id)
            .Join(db.Set<AppUser>(), r => r.AppUserId, u => u.Id, (_, u) => u)
            .AnyAsync(u => u.Status == UserStatus.Active, cancellationToken);
        if (held)
        {
            throw new RoleInUseException();
        }

        role.Disable();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "disabled", id);
    }

    public async Task EnableAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockOrganisationAsync(currentTenant, cancellationToken);
        var role = await LoadAsync(id, rowVersion, cancellationToken);
        role.Enable();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "enabled", id);
    }

    // Through the tenant filter: another organisation's role is not found. Under the organisation's lock, which every
    // write of a role takes, so the version read here is still the row's at the save.
    private async Task<OrganisationRole> LoadAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        var role = await db.Set<OrganisationRole>().SingleOrDefaultAsync(r => r.Id == id, cancellationToken) ?? throw new NotFoundException("Role", id);
        DemoAccountRules.EnsureMayChangeRole(role, await db.HasSharedAccountsAsync(cancellationToken));
        return db.Entry(role).Property<uint>(AuditColumns.RowVersion).CurrentValue == rowVersion ? role : throw new ConflictException("Role", id);
    }

    private Task<List<Guid>> PermissionIdsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        db.Set<Permission>().Where(p => codes.Contains(p.Code)).Select(p => p.Id).ToListAsync(cancellationToken);

    private static void EnsureAllowed(IReadOnlyCollection<string> permissions, bool isOrganisationAdmin)
    {
        if (RolePermissionRules.Problem(permissions, isOrganisationAdmin) is { } problem)
        {
            throw new FieldInvalidException(nameof(IRoleFields.Permissions), problem);
        }
    }

    private async Task EnsureNameFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        // An organisation has a handful of roles, so the names are compared here, by the same rule whatever the
        // database's collation.
        var names = await db.Set<OrganisationRole>().Where(r => r.Id != exceptId).Select(r => r.Name).ToListAsync(cancellationToken);
        if (names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new FieldInvalidException(nameof(IRoleFields.Name), "Another role has this name.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Role {RoleId} {Change}")]
    private static partial void LogWrite(ILogger logger, string change, Guid roleId);
}
