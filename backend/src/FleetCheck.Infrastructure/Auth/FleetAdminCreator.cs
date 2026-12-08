using System.Data.Common;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>Creates FleetAdmin from its secrets (SPEC FR-A4); see <see cref="IFleetAdminCreator"/>.</summary>
/// <remarks>
/// <para>
/// No log line holds the email or the password: both are secrets. The messages give the new user's ID at most.
/// Exceptions are logged with their message, which holds no values because Npgsql's "Include Error Detail" and
/// EF Core's sensitive data logging are both off; neither is set anywhere in the repository.
/// </para>
/// <para>
/// The insert goes through SaveChanges, so the audit interceptor records it with no user (FR-L1). That row holds
/// the email, as for every platform user; only the Super Admin reads the platform audit log.
/// </para>
/// </remarks>
internal sealed partial class FleetAdminCreator(
    FleetCheckDbContext db,
    IPasswordHashing hashing,
    ILogger<FleetAdminCreator> logger) : IFleetAdminCreator
{
    public const string DisplayName = "FleetAdmin";

    // The unique index on lower(email) of platform_user, created by the migration (UserConfigurations).
    private const string _emailIndex = "ux_platform_user_lower_email";

    public async Task CreateAsync(string email, string initialPassword, CancellationToken cancellationToken)
    {
        var address = UserFields.Email(email);
        try
        {
            await CreateOrSkipAsync(address, initialPassword, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: _emailIndex })
        {
            // Another instance starting at the same moment inserted it first: nothing to do. Only this index
            // counts; any other unique violation is a real error, below.
            db.ChangeTracker.Clear();
            LogCreatedElsewhere(logger);
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException || exception is InvalidOperationException { InnerException: DbException })
        {
            db.ChangeTracker.Clear();
            LogFailed(logger, exception);
        }
    }

    private async Task CreateOrSkipAsync(string email, string initialPassword, CancellationToken cancellationToken)
    {
        // Any status: a disabled FleetAdmin is never re-enabled, and the password is never reset from the secret.
        if (await db.Set<PlatformUser>().AnyAsync(u => u.Email == email, cancellationToken))
        {
            LogAlreadyThere(logger);
            return;
        }

        // Email is unique across both user tables (SPEC 3.2), and no index spans them: an organisation user,
        // in any organisation, keeps it.
        if (await AnyOrganisationUserHasAsync(email, cancellationToken))
        {
            LogEmailTaken(logger);
            return;
        }

        var superAdmin = await db.Set<Role>().SingleAsync(r => r.Code == SystemRoles.SuperAdmin, cancellationToken);

        // A changed email secret creates a second Super Admin (FR-A4); say so louder. The public demo Super Admin
        // does not count: it is still there when FleetAdmin is first created on the live site.
        var anotherSuperAdmin = await db.Set<PlatformUserRole>()
            .Where(r => r.RoleId == superAdmin.Id)
            .Join(db.Set<PlatformUser>(), r => r.PlatformUserId, u => u.Id, (r, u) => u)
            .AnyAsync(u => u.Status == UserStatus.Active && !u.IsDemo, cancellationToken);

        var user = new PlatformUser(email, DisplayName, hashing.Hash(initialPassword));
        db.Add(user);
        db.Add(new PlatformUserRole(user.Id, superAdmin));
        // One SaveChanges: the user and its role in one transaction, so a failed insert leaves no role behind.
        await db.SaveChangesAsync(cancellationToken);

        if (anotherSuperAdmin)
        {
            LogCreatedBesideAnother(logger, user.Id);
        }
        else
        {
            LogCreated(logger, user.Id);
        }
    }

    // Looks in each organisation inside its own tenant scope, with the tenant filter on, as the background jobs do
    // (CLAUDE.md): the filter is never switched off, and the read gives only whether such a row exists. A start-up
    // step is not a Super Admin action, so PlatformQuery is not for it (Architecture.Tests/PlatformQueryCallerTests).
    // It runs only until FleetAdmin exists, and organisations are few.
    private async Task<bool> AnyOrganisationUserHasAsync(string email, CancellationToken cancellationToken)
    {
        var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        foreach (var tenantId in tenantIds)
        {
            using (TenantScope.For(tenantId))
            {
                if (await db.Set<AppUser>().AnyAsync(u => u.Email == email, cancellationToken))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "FleetAdmin created as user {UserId}")]
    private static partial void LogCreated(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FleetAdmin created as user {UserId} while another active Super Admin exists: was the email secret changed?")]
    private static partial void LogCreatedBesideAnother(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "FleetAdmin already exists; nothing changed")]
    private static partial void LogAlreadyThere(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "FleetAdmin was created by another instance starting at the same time; nothing changed")]
    private static partial void LogCreatedElsewhere(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "FleetAdmin not created: its email belongs to an organisation user")]
    private static partial void LogEmailTaken(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "FleetAdmin not created because of a database error; the next start tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
