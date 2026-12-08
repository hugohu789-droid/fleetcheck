using FleetCheck.Application.Common;
using FleetCheck.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// One of the two places the tenant filter may be switched off (SPEC 7.1 rule 2), for Super Admin
/// features, including the start-up check that no organisation user has FleetAdmin's email (SPEC FR-A4),
/// where there is no signed-in user and the log names none. The other is <see cref="SignInLookup"/>, for sign-in (accounts by email, refresh tokens by hash). Architecture.Tests/QueryFilterTests
/// fails if IgnoreQueryFilters is called anywhere else. Every call is logged with the user and the reason.
/// </summary>
internal sealed partial class PlatformQuery(FleetCheckDbContext db, ICurrentUser currentUser, ILogger<PlatformQuery> logger)
    : IPlatformQuery
{
    public IQueryable<T> AllTenants<T>(string reason) where T : class, ITenantOwned
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        LogAllTenants(logger, typeof(T).Name, currentUser.UserId, reason);

        // Only the tenant filter is switched off; any other named filter added later still applies.
        return db.Set<T>().IgnoreQueryFilters([FleetCheckDbContext.TenantFilter]);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Platform query on {Entity} across all organisations by user {UserId}: {Reason}")]
    private static partial void LogAllTenants(ILogger logger, string entity, Guid? userId, string reason);
}
