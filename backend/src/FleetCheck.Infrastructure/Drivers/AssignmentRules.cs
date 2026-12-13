using System.Linq.Expressions;
using FleetCheck.Domain.Drivers;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Drivers;

/// <summary>What archiving a driver or a vehicle, or returning a vehicle, does to assignments (specs/vehicles.md, FR-V4).</summary>
internal static class AssignmentRules
{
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
