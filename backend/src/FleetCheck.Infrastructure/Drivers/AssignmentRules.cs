using System.Linq.Expressions;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Drivers;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Drivers;

/// <summary>
/// What archiving a driver or a vehicle, or returning a vehicle, does to assignments (specs/vehicles.md, FR-V4), and the
/// driver's lock that goes with it.
/// </summary>
internal static class AssignmentRules
{
    /// <summary>
    /// Locks the driver's row until the transaction ends. Found through the tenant filter first, then locked by its ID, as
    /// <c>VisibleVehicles.LockAsync</c> does for a vehicle.
    /// </summary>
    /// <returns>The driver as they are now, which cannot change before the transaction ends; not tracked.</returns>
    /// <exception cref="NotFoundException">No such driver in the current organisation.</exception>
    public static async Task<Driver> LockDriverAsync(this FleetCheckDbContext db, Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Set<Driver>().AnyAsync(d => d.Id == id, cancellationToken))
        {
            throw new NotFoundException("Driver", id);
        }

        return await db.Set<Driver>().FromSql($"SELECT *, xmin FROM driver WHERE id = {id} FOR UPDATE")
            .AsNoTracking().SingleAsync(cancellationToken);
    }

    /// <summary>
    /// Archiving a driver or a vehicle ends its open assignments on that date. The caller holds that row's lock and saves
    /// in its transaction.
    /// </summary>
    public static async Task EndOpenAssignmentsAsync(
        this FleetCheckDbContext db, Expression<Func<VehicleAssignment, bool>> which, DateOnly today, CancellationToken cancellationToken)
    {
        foreach (var assignment in await db.Set<VehicleAssignment>().Where(which).Where(a => a.EndDate == null).ToListAsync(cancellationToken))
        {
            assignment.EndToday(today);
        }
    }

    /// <summary>
    /// Ends it today. It can start after today only when the organisation's time zone was moved back since; it then ends
    /// on its first day, so archiving or returning is never refused for it.
    /// </summary>
    public static void EndToday(this VehicleAssignment assignment, DateOnly today)
    {
        var end = assignment.StartDate > today ? assignment.StartDate : today;
        assignment.End(end, end);
    }
}
