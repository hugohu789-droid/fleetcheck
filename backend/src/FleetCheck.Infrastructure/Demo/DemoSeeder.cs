using System.Data.Common;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Tenants;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Demo;

/// <summary>Writes the demo organisations and accounts (FR-A4); see <see cref="IDemoSeeder"/>.</summary>
/// <remarks>
/// <para>
/// A separate seeder, not a migration, so the demo data can be reset later (I6) without touching the schema
/// (docs/database.md, Seed data). It writes everything or nothing, in one transaction, and only when no
/// organisation user has a demo account's email yet: the seed is one transaction, so one of them found means the
/// whole seed is there. Organisation users are tenant-owned, so each organisation is read inside its own tenant
/// scope, with the filter on, and the read gives only whether such a row exists (as FleetAdminCreator).
/// No platform user is seeded (FR-A4): earlier versions seeded a public Super Admin, which
/// DemoSuperAdminRetirement now disables; on a database that has it, the four accounts are there too, so this skips.
/// </para>
/// <para>
/// Emails are unique across both user tables (SPEC 3.2). Among organisation users the unique index on
/// lower(email) covers every organisation, so a second replica seeding at the same moment fails the save and
/// rolls the whole seed back. The four emails are checked against platform_user first.
/// </para>
/// <para>
/// Database errors are logged and the API starts without the demo data, as the cleanup job does; the next
/// start tries again.
/// </para>
/// </remarks>
internal sealed partial class DemoSeeder(FleetCheckDbContext db, IPasswordHashing hashing, ILogger<DemoSeeder> logger) : IDemoSeeder
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(db.Database.GetConnectionString()))
        {
            LogNoConnectionString(logger);
            return;
        }

        try
        {
            await SeedOrSkipAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            LogFailed(logger, exception);
            db.ChangeTracker.Clear();
        }
    }

    private static bool IsDatabaseError(Exception exception) =>
        exception is DbException or DbUpdateException || exception is InvalidOperationException { InnerException: DbException };

    private async Task SeedOrSkipAsync(CancellationToken cancellationToken)
    {
        var emails = DemoAccounts.All.Select(a => a.Email).ToList();
        if (await AnyOrganisationUserHasAsync(emails, cancellationToken))
        {
            LogAlreadySeeded(logger);
            return;
        }

        var taken = await db.Set<PlatformUser>().AsNoTracking()
            .Where(u => emails.Contains(u.Email))
            .Select(u => u.Email)
            .ToListAsync(cancellationToken);
        if (taken.Count > 0)
        {
            LogEmailTaken(logger, taken.Count);
            return;
        }

        var passwordHash = hashing.Hash(DemoAccounts.Password);
        var roles = await db.Set<Role>().ToDictionaryAsync(r => r.Code, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var organisation in DemoAccounts.All.GroupBy(a => a.Organisation))
        {
            var tenant = new Tenant(organisation.Key);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);

            // The users are tenant-owned: written inside their organisation's scope, which sets tenant_id.
            using (TenantScope.For(tenant.Id))
            {
                foreach (var account in organisation)
                {
                    var user = new AppUser(account.Email, account.DisplayName, passwordHash, isDemo: true);
                    db.Add(user);
                    db.Add(new UserRole(user.Id, roles[account.RoleCode]));
                }

                await db.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        LogSeeded(logger, DemoAccounts.All.Count);
    }

    // Whether any organisation has a user with one of these emails, read in each organisation inside its own tenant
    // scope: the filter is never switched off, and the read gives only whether such a row exists. Organisations
    // are few.
    private async Task<bool> AnyOrganisationUserHasAsync(List<string> emails, CancellationToken cancellationToken)
    {
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenantIds)
        {
            using (TenantScope.For(tenantId))
            {
                if (await db.Set<AppUser>().AnyAsync(u => emails.Contains(u.Email), cancellationToken))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: {Count} demo accounts and their organisations written")]
    private static partial void LogSeeded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: already there")]
    private static partial void LogAlreadySeeded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo data not written: {Count} demo email(s) already belong to platform users")]
    private static partial void LogEmailTaken(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo data: no connection string; nothing written")]
    private static partial void LogNoConnectionString(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo data not written; the next start tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
