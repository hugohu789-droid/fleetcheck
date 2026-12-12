using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Drivers;

/// <summary>
/// A driver assigned to a vehicle, from a day to a day (specs/vehicles.md, FR-V4). Current while it has no end date, so
/// ending it takes effect at once, whatever the date. Kept as history, never deleted.
/// </summary>
public sealed class VehicleAssignment : Entity, ITenantOwned
{
    /// <param name="today">The organisation's date, from the caller: Domain reads no clock.</param>
    /// <exception cref="AssignmentDateException">The start is in the future.</exception>
    public VehicleAssignment(Guid vehicleId, Guid driverId, DateOnly startDate, DateOnly today)
    {
        if (startDate > today)
        {
            throw new AssignmentDateException(isStart: true, "An assignment starts today or earlier.");
        }

        VehicleId = vehicleId;
        DriverId = driverId;
        StartDate = startDate;
    }

    // For EF Core, which sets the stored values.
    private VehicleAssignment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid VehicleId { get; private set; }

    public Guid DriverId { get; private set; }

    public DateOnly StartDate { get; private set; }

    /// <summary>Null while current.</summary>
    public DateOnly? EndDate { get; private set; }

    /// <exception cref="AssignmentDateException">The end is before the start or in the future.</exception>
    /// <exception cref="InvalidOperationException">It has ended already; its dates are history.</exception>
    public void End(DateOnly endDate, DateOnly today)
    {
        if (EndDate is not null)
        {
            throw new InvalidOperationException("The assignment has already ended.");
        }

        if (endDate < StartDate || endDate > today)
        {
            throw new AssignmentDateException(isStart: false, "An assignment ends today or earlier, and not before it started.");
        }

        EndDate = endDate;
    }
}

/// <summary>A date outside the rules of FR-V4. Returned as 400 on that date's field.</summary>
/// <param name="isStart">The start date is wrong; otherwise the end date.</param>
public sealed class AssignmentDateException(bool isStart, string message) : Exception(message)
{
    public bool IsStart { get; } = isStart;
}
