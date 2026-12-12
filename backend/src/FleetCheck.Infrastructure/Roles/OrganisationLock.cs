using FleetCheck.Application.Common;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Roles;

/// <summary>The lock that writes of an organisation's users and roles take first, so they run one after the other.</summary>
internal static class OrganisationLock
{
    /// <summary>
    /// Locks the current organisation's row until the transaction ends. It is the token's, or on a platform endpoint the
    /// route's, through TenantScope (SPEC 7.1 rule 1 and its exception). FOR NO KEY UPDATE, not FOR UPDATE: see the
    /// remarks of UserUpdates.
    /// </summary>
    public static async Task LockOrganisationAsync(this FleetCheckDbContext db, ICurrentTenant currentTenant, CancellationToken cancellationToken)
    {
        var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
        // Only the ID is read: the lock is what matters, and EF Core cannot read a whole organisation from raw SQL (its
        // contact and addresses are complex properties). PostgreSQL keeps the lock inside the FROM subquery EF wraps it in.
        _ = await db.Tenants.FromSql($"SELECT *, xmin FROM tenant WHERE id = {tenantId} FOR NO KEY UPDATE").Select(t => t.Id).SingleAsync(cancellationToken);
    }
}
