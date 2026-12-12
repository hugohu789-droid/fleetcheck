using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Users;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Auth;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Infrastructure.Users;

/// <summary>
/// The writes of the current organisation's users (FR-U1 to FR-U3), by its Org Admin or, through the platform endpoints
/// (SPEC 7.1 rule 1, exception), by the Super Admin. All go through the tenant filter: another
/// organisation's user is never loaded, so it gets the same 404 as a made-up ID (SPEC 7.1 rule 7).
/// </summary>
/// <remarks>
/// <para>
/// Every write runs in one transaction. Those that can change how many active Org Admins there are (create, edit,
/// disable, enable) first lock the organisation's row FOR NO KEY UPDATE, so two admins disabling each other at once run
/// one after the other and the second sees the first's change (specs/users.md). The user limit (FR-U3) will use the
/// same lock once subscriptions exist. Not FOR UPDATE: a sign-in or rotation locks its user's row and then, for its new
/// token's foreign key to the organisation, the organisation's row FOR KEY SHARE, the opposite order. FOR UPDATE would
/// block that and the two could deadlock; FOR NO KEY UPDATE does not.
/// </para>
/// <para>
/// Optimistic concurrency on the user row: the version read is compared before the change (a stale copy gets 409 even
/// when nothing changes), and the UPDATE matches the version loaded, so a write committed in between matches nothing.
/// </para>
/// <para>
/// Disable and reset, which revoke the user's refresh tokens, then use the lock order of <see cref="PasswordChanges"/>:
/// the user row FOR UPDATE, then its unrevoked refresh tokens FOR UPDATE in ID order. FOR UPDATE on the user row, not
/// the FOR NO KEY UPDATE of a plain UPDATE, is what blocks the FOR KEY SHARE a new token's foreign-key check takes: a
/// sign-in that inserts a token waits until disable or reset commits, and then fails (disabled, or a different password
/// hash); a rotation waits too, and then finds its token revoked. A sign-in or rotation that got the user row first
/// commits before the write reads the tokens, so its new token is revoked with the others: no token escapes.
/// </para>
/// </remarks>
internal sealed partial class UserUpdates(
    FleetCheckDbContext db,
    ICurrentTenant currentTenant,
    IPasswordHashing hashing,
    TimeProvider time,
    ILogger<UserUpdates> logger) : IUserUpdates
{
    // The database's unique index on lower(email) across every organisation's users (AppUser, remarks).
    private const string _emailIndex = "ux_app_user_lower_email";
    private const string _emailUsed = "This email is already used.";

    public async Task<(Guid Id, string TemporaryPassword)> CreateAsync(NewUser user, CancellationToken cancellationToken)
    {
        // Email is unique across both user tables (SPEC 3.2). No index spans them, so the platform users are looked up
        // here; organisation users, in every organisation, are refused by their unique index on save, below.
        if (await db.Set<PlatformUser>().AnyAsync(u => u.Email == user.Email, cancellationToken))
        {
            throw new FieldInvalidException(nameof(CreateUserRequest.Email), _emailUsed);
        }

        var roles = await RolesAsync(user.Roles, cancellationToken);
        var password = TemporaryPasswords.New();
        // Hashed before the transaction: the hash is slow on purpose, and the organisation's lock would be held meanwhile.
        var hash = hashing.Hash(password);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockOrganisationAsync(cancellationToken);
        var created = AppUser.WithTemporaryPassword(user.Email, user.DisplayName, hash, user.Phone, user.JobTitle);
        db.Add(created);
        foreach (var role in roles)
        {
            db.Add(new UserRole(created.Id, role));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: _emailIndex })
        {
            // An organisation user, in this or any organisation, has the email (accepted, specs/users.md).
            LogEmailUsed(logger, created.Id);
            throw new FieldInvalidException(nameof(CreateUserRequest.Email), _emailUsed);
        }

        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "created", created.Id);
        return (created.Id, password);
    }

    public async Task UpdateAsync(Guid id, UserChanges changes, uint rowVersion, Guid actorId, CancellationToken cancellationToken)
    {
        var roles = changes.Roles is null ? null : await RolesAsync(changes.Roles, cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockOrganisationAsync(cancellationToken);
        var user = await LoadAsync(id, rowVersion, cancellationToken);
        user.UpdateProfile(changes.DisplayName, changes.Phone, changes.JobTitle);

        if (roles is null)
        {
            await SaveAsync(id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            LogWrite(logger, "updated", id);
            return;
        }

        var current = await db.Set<UserRole>().Where(r => r.AppUserId == id).ToListAsync(cancellationToken);
        var orgAdminId = await OrgAdminRoleIdAsync(cancellationToken);
        var losesOrgAdmin = current.Any(r => r.RoleId == orgAdminId) && roles.All(r => r.Id != orgAdminId);
        if (losesOrgAdmin && id == actorId)
        {
            throw new FieldInvalidException(nameof(UpdateUserRequest.Roles), "You cannot remove your own Org Admin role.");
        }

        if (losesOrgAdmin && user.Status == UserStatus.Active)
        {
            await EnsureAnotherActiveOrgAdminAsync(id, orgAdminId, cancellationToken);
        }

        // Replace the roles: remove the ones not kept, add the new ones.
        var removed = current.Where(r => roles.All(role => role.Id != r.RoleId)).ToList();
        var added = roles.Where(role => current.All(r => r.RoleId != role.Id)).ToList();
        db.RemoveRange(removed);
        foreach (var role in added)
        {
            db.Add(new UserRole(id, role));
        }

        // The roles live in their own table, so a change to them alone would not touch the user row and its version:
        // a second edit from the same read would then overwrite this one unseen. Marking the row changed moves the version.
        if (removed.Count > 0 || added.Count > 0)
        {
            db.Entry(user).State = EntityState.Modified;
        }

        await SaveAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "updated", id);
    }

    public async Task DisableAsync(Guid id, uint rowVersion, Guid actorId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockOrganisationAsync(cancellationToken);
        var user = await LoadAsync(id, rowVersion, cancellationToken, lockRow: true);
        user.Disable(actorId, time.GetUtcNow());

        var orgAdminId = await OrgAdminRoleIdAsync(cancellationToken);
        if (await db.Set<UserRole>().AnyAsync(r => r.AppUserId == id && r.RoleId == orgAdminId, cancellationToken))
        {
            await EnsureAnotherActiveOrgAdminAsync(id, orgAdminId, cancellationToken);
        }

        await RevokeTokensAsync(id, cancellationToken);
        await SaveAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "disabled", id);
    }

    public async Task EnableAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockOrganisationAsync(cancellationToken);
        var user = await LoadAsync(id, rowVersion, cancellationToken);
        user.Enable();
        await SaveAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "enabled", id);
    }

    public async Task<string> ResetPasswordAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        var password = TemporaryPasswords.New();
        var hash = hashing.Hash(password);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await LoadAsync(id, rowVersion, cancellationToken, lockRow: true);
        user.ResetPassword(hash);
        await RevokeTokensAsync(id, cancellationToken);
        await SaveAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "given a new temporary password", id);
        return password;
    }

    // The current organisation's row, locked until the transaction ends. It is the token's, or on a
    // platform endpoint the route's, through TenantScope (SPEC 7.1 rule 1 and its exception).
    private async Task LockOrganisationAsync(CancellationToken cancellationToken)
    {
        var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
        // Only the ID is read: the lock is what matters, and EF Core cannot read a whole organisation from raw SQL (its
        // contact and addresses are complex properties). PostgreSQL keeps the lock inside the FROM subquery EF wraps it in.
        _ = await db.Tenants.FromSql($"SELECT *, xmin FROM tenant WHERE id = {tenantId} FOR NO KEY UPDATE").Select(t => t.Id).SingleAsync(cancellationToken);
    }

    // The user, through the tenant filter, which EF Core adds around raw SQL too: another organisation's user is not
    // found. Locked FOR UPDATE when its refresh tokens are revoked next (remarks). Then the shared account (FR-A4) and
    // the version.
    private async Task<AppUser> LoadAsync(Guid id, uint rowVersion, CancellationToken cancellationToken, bool lockRow = false)
    {
        // The organisation is inside the locking SQL as well: PostgreSQL need not push the filter EF Core adds around it
        // into a sub-SELECT with FOR UPDATE, and another organisation's row must never be locked, even briefly.
        var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
        var users = lockRow
            ? db.Set<AppUser>().FromSql($"SELECT *, xmin FROM app_user WHERE id = {id} AND tenant_id = {tenantId} FOR UPDATE")
            : db.Set<AppUser>().Where(u => u.Id == id);
        var user = await users.SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("User", id);
        DemoAccountRules.EnsureOrganisationMayChange(user);
        if (db.Entry(user).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion)
        {
            throw new ConflictException("User", id);
        }

        return user;
    }

    private async Task<List<Role>> RolesAsync(IReadOnlyList<string> codes, CancellationToken cancellationToken)
    {
        // The validator allows organisation roles only; the Domain (UserRole) refuses a platform role as well (FR-U2).
        var roles = await db.Set<Role>().Where(r => codes.Contains(r.Code)).ToListAsync(cancellationToken);
        return roles.Count == codes.Count ? roles : throw new FieldInvalidException(nameof(CreateUserRequest.Roles), "Unknown role.");
    }

    private async Task<Guid> OrgAdminRoleIdAsync(CancellationToken cancellationToken) =>
        await db.Set<Role>().Where(r => r.Code == SystemRoles.OrgAdmin).Select(r => r.Id).SingleAsync(cancellationToken);

    // Under the organisation's lock: some other active user of this organisation holds org_admin.
    private async Task EnsureAnotherActiveOrgAdminAsync(Guid id, Guid orgAdminId, CancellationToken cancellationToken)
    {
        var another = await db.Set<UserRole>()
            .Where(r => r.RoleId == orgAdminId && r.AppUserId != id)
            .Join(db.Set<AppUser>(), r => r.AppUserId, u => u.Id, (r, u) => u)
            .AnyAsync(u => u.Status == UserStatus.Active, cancellationToken);
        if (!another)
        {
            throw new LastOrgAdminException();
        }
    }

    private async Task RevokeTokensAsync(Guid id, CancellationToken cancellationToken)
    {
        var tokens = await db.Set<RefreshToken>()
            .FromSql($"SELECT *, xmin FROM refresh_token WHERE app_user_id = {id} AND revoked_at IS NULL ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        foreach (var token in tokens)
        {
            token.Revoke(now);
        }
    }

    private async Task SaveAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write committed between the load and the save.
            LogConflict(logger, id);
            throw new ConflictException("User", id);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} {Change}")]
    private static partial void LogWrite(ILogger logger, string change, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} not saved: changed by another write since it was read")]
    private static partial void LogConflict(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} not created: the email is already used")]
    private static partial void LogEmailUsed(ILogger logger, Guid userId);
}
