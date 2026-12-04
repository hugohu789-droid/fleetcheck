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
/// (docs/database.md, Seed data). It writes everything or nothing, in one transaction, and only when the
/// demo Super Admin is not there yet: that row is written last, so it marks a finished seed. Reading it
/// needs no tenant filter (platform_user is not tenant-owned).
/// </para>
/// <para>
/// Emails are unique across both user tables (SPEC 3.2). Among organisation users the unique index on
/// lower(email) covers every organisation, so a demo email already taken there, or a second replica seeding
/// at the same moment, fails the save and rolls the whole seed back. The four organisation emails are
/// checked against platform_user first. The one case left, the demo Super Admin's email on an organisation
/// user, cannot arise while no feature creates users (FR-U1 will refuse it), and sign-in refuses an email
/// found in both tables anyway.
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
        var taken = await db.Set<PlatformUser>().AsNoTracking()
            .Where(u => emails.Contains(u.Email))
            .Select(u => u.Email)
            .ToListAsync(cancellationToken);
        var superAdmin = DemoAccounts.All.Single(a => a.Organisation is null);
        if (taken.Contains(superAdmin.Email))
        {
            LogAlreadySeeded(logger);
            return;
        }

        if (taken.Count > 0)
        {
            LogEmailTaken(logger, string.Join(", ", taken));
            return;
        }

        var passwordHash = hashing.Hash(DemoAccounts.Password);
        var roles = await db.Set<Role>().ToDictionaryAsync(r => r.Code, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // The Where keeps only accounts with an organisation, so the key is never null.
        foreach (var organisation in DemoAccounts.All.Where(a => a.Organisation is not null).GroupBy(a => a.Organisation!))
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

        var platformUser = new PlatformUser(superAdmin.Email, superAdmin.DisplayName, passwordHash, isDemo: true);
        db.Add(platformUser);
        db.Add(new PlatformUserRole(platformUser.Id, roles[superAdmin.RoleCode]));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogSeeded(logger, DemoAccounts.All.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: {Count} demo accounts and their organisations written")]
    private static partial void LogSeeded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data: already there")]
    private static partial void LogAlreadySeeded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo data not written: a platform user already has the demo email(s) {Emails}")]
    private static partial void LogEmailTaken(ILogger logger, string emails);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo data: no connection string; nothing written")]
    private static partial void LogNoConnectionString(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo data not written; the next start tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
