using FleetCheck.Application.Common;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Compliance;

/// <summary>"Today" for the current organisation: the date in its time zone (specs/compliance-engine.md, Demo v1).</summary>
internal static class OrganisationDate
{
    // The tenant table is not tenant-owned; the row read is the current tenant's own, from ICurrentTenant (SPEC 7.1
    // rule 1).
    public static async Task<DateOnly> TodayAsync(
        FleetCheckDbContext db, ICurrentTenant currentTenant, IBusinessDate businessDate, CancellationToken cancellationToken)
    {
        var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
        var timeZone = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.TimeZone).SingleAsync(cancellationToken);
        return businessDate.TodayIn(timeZone);
    }
}
