using FleetCheck.Application.Common;
using FleetCheck.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// The only place the tenant filter may be switched off (SPEC 7.1 rule 2); Architecture.Tests fails if
/// IgnoreQueryFilters is called anywhere else. Every call is logged with the user and the reason.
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
