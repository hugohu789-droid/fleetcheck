using System.Data.Common;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Auth;

/// <summary>Retires the old public Super Admin (SPEC FR-A4); see <see cref="IDemoSuperAdminRetirement"/>.</summary>
/// <remarks>
/// <para>
/// One transaction, with the lock order of <see cref="PasswordChanges"/>: the account row FOR UPDATE, then its unrevoked
/// refresh tokens FOR UPDATE in ID order.
/// <list type="bullet">
/// <item>A sign-in that read the account as active waits for the row (FOR SHARE in
/// <see cref="RefreshTokens.IssueForSignInAsync"/>), then finds it Disabled and gets no session.</item>
/// <item>A refresh that read the account as active waits for the row (FOR KEY SHARE in RotateAsync), then reads its
/// token already revoked and is refused (Lost). A refresh after the commit is refused by its active check.</item>
/// <item>A second instance starting at the same time waits for the row, then finds it Disabled and no token left.</item>
/// </list>
/// Access tokens issued before the commit stay valid until they expire, at most 15 minutes (JwtOptions.Lifetime):
/// requests do not check the account's status, as for any disabled account. FR-A4 asks for the refresh tokens.
/// </para>
/// <para>
/// The tokens are revoked at every start once another Super Admin exists, even when the account was already
/// disabled, so none is left from an earlier race. Nothing is deleted. The account update is audited with no user
/// (FR-L1); no log line holds the email.
/// </para>
/// <para>
/// A database error is logged and the API starts; the next start tries again (SPEC FR-A4, docs/backend.md). That
/// includes a missing, malformed or unreachable database: creating the context and opening its connection throw
/// then, so both are done inside the guard, as the health check does (DatabaseStatus), and the API still starts
/// and reports the database down. The exception is logged, never the connection string.
/// </para>
/// </remarks>
internal sealed partial class DemoSuperAdminRetirement(
    IServiceProvider services,
    TimeProvider time,
    ILogger<DemoSuperAdminRetirement> logger) : IDemoSuperAdminRetirement
{
    /// <summary>The old public Super Admin's email, seeded by earlier versions; stored trimmed and lower case.</summary>
    public const string Email = "superadmin@demo.fleetcheck.test";

    public async Task RetireAsync(CancellationToken cancellationToken)
    {
        // The context's connection string is read and converted when it is created, and parsed when the connection
        // opens: a missing or malformed one throws there, and an unreachable server fails the open. Only the types
        // those throw are caught, so most faults in the code still stop the start. A service missing from the container
        // does not: it throws InvalidOperationException, as a missing connection string does.
        FleetCheckDbContext db;
        try
        {
            db = services.GetRequiredService<FleetCheckDbContext>();
            await db.Database.OpenConnectionAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbException or ArgumentException or InvalidOperationException or FormatException)
        {
            LogNoDatabase(logger, exception);
            return;
        }

        try
        {
            await RetireOrSkipAsync(db, cancellationToken);
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException || exception is InvalidOperationException { InnerException: DbException })
        {
            db.ChangeTracker.Clear();
            LogFailed(logger, exception);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task RetireOrSkipAsync(FleetCheckDbContext db, CancellationToken cancellationToken)
    {
        // Disposed without a commit on every early return, which rolls back and releases the lock.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // (xmin is a system column, which * leaves out; the row version needs it.)
        var account = await db.Set<PlatformUser>()
            .FromSql($"SELECT *, xmin FROM platform_user WHERE email = {Email} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            LogNotThere(logger);
            return;
        }

        // FR-A4: only once another active Super Admin exists, so the platform is never left without one. Demo
        // accounts do not count: their passwords are public.
        var superAdmin = await db.Set<Role>().SingleAsync(r => r.Code == SystemRoles.SuperAdmin, cancellationToken);
        var anotherSuperAdmin = await db.Set<PlatformUserRole>()
            .Where(r => r.RoleId == superAdmin.Id)
            .Join(db.Set<PlatformUser>(), r => r.PlatformUserId, u => u.Id, (r, u) => u)
            .AnyAsync(u => u.Id != account.Id && u.Status == UserStatus.Active && !u.IsDemo, cancellationToken);
        if (!anotherSuperAdmin)
        {
            LogKept(logger);
            return;
        }

        var disabledNow = account.Status == UserStatus.Active;
        if (disabledNow)
        {
            account.Disable();
        }

        var tokens = await db.Set<PlatformRefreshToken>()
            .FromSql($"SELECT *, xmin FROM platform_refresh_token WHERE platform_user_id = {account.Id} AND revoked_at IS NULL ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        foreach (var token in tokens)
        {
            token.Revoke(now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (disabledNow || tokens.Count > 0)
        {
            LogRetired(logger, account.Id, tokens.Count);
        }
        else
        {
            LogAlreadyRetired(logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Old Super Admin {UserId} disabled; {Count} refresh tokens revoked")]
    private static partial void LogRetired(ILogger logger, Guid userId, int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Old Super Admin already disabled; nothing changed")]
    private static partial void LogAlreadyRetired(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Old Super Admin kept: no other active Super Admin yet; the next start tries again")]
    private static partial void LogKept(ILogger logger);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No old Super Admin; nothing to retire")]
    private static partial void LogNotThere(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Old Super Admin not retired: the database could not be reached; the next start tries again")]
    private static partial void LogNoDatabase(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Old Super Admin not retired because of a database error; the next start tries again")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
