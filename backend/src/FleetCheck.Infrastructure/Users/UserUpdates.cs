using FleetCheck.Application.Common;
using FleetCheck.Application.Users;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Users;

/// <summary>
/// Optimistic concurrency, no lock: the UPDATE matches the row version (xmin) and tenant_id, so a write that
/// committed after the load makes it match nothing. Other writers of an app_user row: a password change locks it
/// FOR UPDATE, so a rename's UPDATE waits for it, and then matches nothing if the change committed, or goes ahead
/// if it rolled back. A sign-in's FOR SHARE makes the UPDATE wait until the sign-in commits; a token rotation's
/// FOR KEY SHARE does not conflict with it.
/// </summary>
internal sealed partial class UserUpdates(FleetCheckDbContext db, ILogger<UserUpdates> logger) : IUserUpdates
{
    public async Task RenameAsync(Guid id, string displayName, uint rowVersion, CancellationToken cancellationToken)
    {
        // Through the tenant filter (SPEC 7.1 rule 3): another organisation's user is never loaded, so it gets the
        // same 404 as a made-up ID (rule 7) and nothing of it can change.
        var user = await db.Set<AppUser>().SingleOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NotFoundException("User", id);

        // Rename first: it refuses a shared account (FR-A4) with 403 whatever version was sent. The loaded user is
        // this organisation's, so the 403 says nothing about another organisation.
        user.Rename(displayName);

        // Then the version, compared even when the name is unchanged: a stale copy gets 409, where EF, seeing no
        // change, would save nothing and answer 200. After this check the version EF matches on save (the one loaded)
        // is the caller's.
        if (db.Entry(user).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion)
        {
            throw new ConflictException("User", id);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write committed between the load and the save. The ID only: the name is personal data.
            LogRenameConflict(logger, id);
            throw new ConflictException("User", id);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Rename of user {UserId} refused: the row changed after it was read")]
    private static partial void LogRenameConflict(ILogger logger, Guid userId);
}
