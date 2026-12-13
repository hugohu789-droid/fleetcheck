using FleetCheck.Application.Common;
using FleetCheck.Domain.Drivers;

namespace FleetCheck.Application.Drivers;

/// <summary>
/// The current organisation's drivers and assignments, read through the tenant filter (SPEC 7.1 rule 2). Implemented in
/// Infrastructure.
/// </summary>
public interface IDrivers
{
    Task<(IReadOnlyList<DriverResponse> Items, int Total)> ListAsync(ListDriversRequest request, CancellationToken cancellationToken);

    Task<DriverDetailResponse?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The vehicle's assignments, current first; null when the organisation has no such vehicle.</summary>
    Task<IReadOnlyList<VehicleAssignmentResponse>?> ForVehicleAsync(Guid vehicleId, CancellationToken cancellationToken);

    Task<VehicleAssignmentResponse?> FindAssignmentAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>
/// Changes to them. A driver, vehicle or assignment the current organisation does not have is a
/// <see cref="NotFoundException"/> (SPEC 7.1 rule 7); a stale version a <see cref="ConflictException"/>.
/// </summary>
public interface IDriverUpdates
{
    Task<Guid> CreateAsync(string name, CancellationToken cancellationToken);

    Task RenameAsync(Guid id, string name, uint rowVersion, CancellationToken cancellationToken);

    /// <summary>Also ends the driver's open assignments today (FR-V4).</summary>
    Task ArchiveAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);

    Task RestoreAsync(Guid id, uint rowVersion, CancellationToken cancellationToken);

    /// <exception cref="FieldInvalidException">Not a user of the organisation, or linked to another driver.</exception>
    Task LinkAsync(Guid id, Guid? userId, uint rowVersion, CancellationToken cancellationToken);

    /// <summary>Returns the assignment's ID.</summary>
    /// <param name="startDate">Null for today.</param>
    /// <exception cref="FieldInvalidException">The vehicle or the driver is archived.</exception>
    /// <exception cref="AlreadyAssignedException">The driver is assigned to the vehicle now.</exception>
    /// <exception cref="AssignmentDateException">The date is outside FR-V4's rules.</exception>
    Task<Guid> AssignAsync(Guid vehicleId, Guid driverId, DateOnly? startDate, CancellationToken cancellationToken);

    /// <param name="endDate">Null for today.</param>
    /// <exception cref="ConflictException">It has ended already.</exception>
    /// <exception cref="AssignmentDateException">The date is outside FR-V4's rules.</exception>
    Task EndAsync(Guid assignmentId, DateOnly? endDate, CancellationToken cancellationToken);
}

/// <summary>One driver and vehicle cannot have two open assignments (FR-V4). Returned as 409.</summary>
public sealed class AlreadyAssignedException() : Exception("This driver is already assigned to this vehicle.");
