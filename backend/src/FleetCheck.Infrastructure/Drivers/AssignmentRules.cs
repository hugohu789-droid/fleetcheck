using System.Linq.Expressions;
using FleetCheck.Domain.Drivers;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Drivers;

/// <summary>What the vehicle queries and writes need of the assignments (specs/vehicles.md, FR-V4).</summary>
internal static class AssignmentRules
{
    /// <summary>
    /// The one answer to "which vehicles are assigned to this user": those with an open assignment to the active driver
    /// linked to them. Read from the database each time, so an ended assignment counts at once.
    /// </summary>
    /// <param name="userId">Null, as outside a request, has none.</param>
    public static IQueryable<VehicleAssignment> AssignedTo(this FleetCheckDbContext db, Guid? userId) =>
        db.Set<VehicleAssignment>().AsNoTracking().Where(a =>
            a.EndDate == null
            && userId != null
            && db.Set<Driver>().Any(d => d.Id == a.DriverId && d.UserId == userId && d.Status == DriverStatus.Active));

    /// <summary>
    /// Archiving a driver or a vehicle ends its open assignments on that date. The caller holds that row's lock and saves
    /// in its transaction.
    /// </summary>
    public static async Task EndOpenAssignmentsAsync(
        this FleetCheckDbContext db, Expression<Func<VehicleAssignment, bool>> which, DateOnly today, CancellationToken cancellationToken)
    {
        foreach (var assignment in await db.Set<VehicleAssignment>().Where(which).Where(a => a.EndDate == null).ToListAsync(cancellationToken))
        {
            // It can start after today only when the organisation's time zone was moved back since; it then ends on its
            // first day, so archiving is never refused for it.
            var end = assignment.StartDate > today ? assignment.StartDate : today;
            assignment.End(end, end);
        }
    }
}
