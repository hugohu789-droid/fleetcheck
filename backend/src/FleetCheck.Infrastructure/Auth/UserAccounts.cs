using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>Organisation users (<c>app_user</c>) and platform users (<c>platform_user</c>) for sign-in and the session.</summary>
internal sealed partial class UserAccounts(FleetCheckDbContext db, IPlatformQuery platformQuery, ILogger<UserAccounts> logger)
    : IUserAccounts
{
    public async Task<SignInAccount?> FindForSignInAsync(string normalisedEmail, CancellationToken cancellationToken)
    {
        // Sign-in comes before anyone knows the organisation (FR-A1), so this is the one place an
        // organisation user is looked up across all organisations, through PlatformQuery (SPEC 7.1 rule 2).
        // It returns only what sign-in needs. ToLower() becomes lower(email), which the unique indexes
        // ux_app_user_lower_email and ux_platform_user_lower_email cover (docs/database.md).
        // These queries run in PostgreSQL, not .NET, so the culture rules do not apply. Npgsql translates
        // ToLower() to lower(email), which the indexes need; ToLowerInvariant(), ToLower(culture) and
        // string.Equals with a StringComparison, which CA1304, CA1311 and CA1862 ask for, are not translated.
#pragma warning disable CA1304, CA1311, CA1862
        var appUsers = await platformQuery.AllTenants<AppUser>("sign-in: find the account by email")
            .AsNoTracking()
            .Where(u => u.Email.ToLower() == normalisedEmail)
            .Select(u => new SignInAccount(u.Id, u.TenantId, u.PasswordHash, u.Status == UserStatus.Active))
            .ToListAsync(cancellationToken);

        var platformUsers = await db.Set<PlatformUser>()
            .AsNoTracking()
            .Where(u => u.Email.ToLower() == normalisedEmail)
            .Select(u => new SignInAccount(u.Id, null, u.PasswordHash, u.Status == UserStatus.Active))
            .ToListAsync(cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862

        // Each table is unique on lower(email), but no index spans both. Nothing creates users yet; the code
        // that will (FR-U1, the demo accounts) must refuse an email the other table already has. Until then,
        // and if it ever happens anyway, sign-in refuses an email found in both rather than guess.
        var matches = appUsers.Concat(platformUsers).ToList();
        if (matches.Count > 1)
        {
            LogAmbiguousEmail(logger, matches.Count);
            return null;
        }

        return matches.SingleOrDefault();
    }

    public async Task<UserAccount?> FindAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            return await db.Set<PlatformUser>()
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new UserAccount(u.Id, u.Email, u.DisplayName, u.Status == UserStatus.Active))
                .SingleOrDefaultAsync(cancellationToken);
        }

        // Through the tenant filter: a user of another organisation is not found (SPEC 7.1 rule 7).
        using var _ = TenantScope.For(tenantId.Value);
        return await db.Set<AppUser>()
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserAccount(u.Id, u.Email, u.DisplayName, u.Status == UserStatus.Active))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<AccountGrants> GetGrantsAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            var platformRoleIds = db.Set<PlatformUserRole>().Where(r => r.PlatformUserId == userId).Select(r => r.RoleId);
            return await GrantsOfAsync(platformRoleIds, cancellationToken);
        }

        // user_role is tenant-owned, so only the roles held in this organisation are read.
        using var _ = TenantScope.For(tenantId.Value);
        var roleIds = db.Set<UserRole>().Where(r => r.AppUserId == userId).Select(r => r.RoleId);
        return await GrantsOfAsync(roleIds, cancellationToken);
    }

    private async Task<AccountGrants> GrantsOfAsync(IQueryable<Guid> roleIds, CancellationToken cancellationToken)
    {
        var roles = await db.Set<Role>()
            .Where(r => roleIds.Contains(r.Id))
            .Select(r => r.Code)
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);

        var permissions = await db.Set<RolePermission>()
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Join(db.Set<Permission>(), rp => rp.PermissionId, p => p.Id, (_, p) => p.Code)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);

        return new AccountGrants(roles, permissions);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sign-in refused: {Count} accounts share the email (app_user and platform_user)")]
    private static partial void LogAmbiguousEmail(ILogger logger, int count);
}
