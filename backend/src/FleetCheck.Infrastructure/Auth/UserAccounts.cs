using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>Organisation users (<c>app_user</c>) and platform users (<c>platform_user</c>) for sign-in and the session.</summary>
internal sealed partial class UserAccounts(FleetCheckDbContext db, SignInLookup signInLookup, ILogger<UserAccounts> logger)
    : IUserAccounts
{
    public async Task<SignInSearch> FindForSignInAsync(string normalisedEmail, CancellationToken cancellationToken)
    {
        // Across every organisation and the platform users: the user names no organisation at sign-in.
        // SignInLookup is the one place allowed to do that for sign-in (SPEC 7.1 rule 2).
        var matches = await signInLookup.FindByEmailAsync(normalisedEmail, cancellationToken);

        // Each table is unique on lower(email), but no index spans both. Nothing creates users yet; the code
        // that will (FR-U1, the demo accounts) must refuse an email the other table already has. Until then,
        // and if it ever happens anyway, sign-in refuses an email found in both rather than guess.
        if (matches.Count > 1)
        {
            LogAmbiguousEmail(logger, matches.Count);
            return new SignInSearch(Account: null, Ambiguous: true);
        }

        return new SignInSearch(matches.SingleOrDefault(), Ambiguous: false);
    }

    public async Task<UserAccount?> FindAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            return await db.Set<PlatformUser>()
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new UserAccount(u.Id, u.Email, u.DisplayName, u.Status == UserStatus.Active, u.IsDemo, null, false, null, null))
                .SingleOrDefaultAsync(cancellationToken);
        }

        // Through the tenant filter: a user of another organisation is not found (SPEC 7.1 rule 7).
        using var _ = TenantScope.For(tenantId.Value);
        // The organisation name is the user's own organisation's, joined through the user found above.
        return await db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Join(db.Tenants, u => u.TenantId, t => t.Id, (u, t) =>
                new UserAccount(u.Id, u.Email, u.DisplayName, u.Status == UserStatus.Active, u.IsDemo, t.Name, u.MustChangePassword, t.MaxFileSizeMb, t.TimeZone))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> MustChangePasswordAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            return false;
        }

        // Through the tenant filter, as FindAsync: another organisation's user is not found.
        using var _ = TenantScope.For(tenantId.Value);
        return await db.Set<AppUser>().AnyAsync(u => u.Id == userId && u.MustChangePassword, cancellationToken);
    }

    public async Task<bool> IsOrganisationOpenAsync(Guid? tenantId, CancellationToken cancellationToken) =>
        tenantId is null
        || await db.Tenants.AnyAsync(t => t.Id == tenantId && (t.Status == TenantStatus.Trial || t.Status == TenantStatus.Active), cancellationToken);

    public async Task<AccountGrants> GetGrantsAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            var platformRoles = db.Set<PlatformUserRole>().Where(r => r.PlatformUserId == userId).Select(r => r.RoleId);
            return new AccountGrants(
                await db.Set<Role>().Where(r => platformRoles.Contains(r.Id)).OrderBy(r => r.Name)
                    .Select(r => new SignedInRole(r.Code, r.Name)).ToListAsync(cancellationToken),
                await CodesAsync(db.Set<RolePermission>().Where(g => platformRoles.Contains(g.RoleId)).Select(g => g.PermissionId), cancellationToken));
        }

        // The organisation's own roles, not the templates they were copied from. All three tables are tenant-owned, so
        // only what is held in this organisation is read. A disabled role grants nothing.
        using var _ = TenantScope.For(tenantId.Value);
        var roles = db.Set<OrganisationRole>()
            .Where(r => r.Status == OrganisationRoleStatus.Active && db.Set<UserRole>().Any(u => u.AppUserId == userId && u.OrganisationRoleId == r.Id));
        return new AccountGrants(
            await roles.OrderBy(r => r.Name).Select(r => new SignedInRole(r.Code, r.Name)).ToListAsync(cancellationToken),
            await CodesAsync(
                db.Set<OrganisationRolePermission>().Where(g => roles.Any(r => r.Id == g.OrganisationRoleId)).Select(g => g.PermissionId),
                cancellationToken));
    }

    public async Task<SignedInDriver?> FindDriverAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            return null;
        }

        using var _ = TenantScope.For(tenantId.Value);
        return await db.Set<Driver>().AsNoTracking()
            .Where(d => d.UserId == userId && d.Status == DriverStatus.Active)
            .Select(d => new SignedInDriver(d.Id, d.Name))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private Task<List<string>> CodesAsync(IQueryable<Guid> permissionIds, CancellationToken cancellationToken) =>
        db.Set<Permission>().Where(p => permissionIds.Contains(p.Id)).Select(p => p.Code).OrderBy(c => c).ToListAsync(cancellationToken);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sign-in refused: {Count} accounts share the email (app_user and platform_user)")]
    private static partial void LogAmbiguousEmail(ILogger logger, int count);
}
