using FleetCheck.Application.Common;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Application.Drivers;

/// <summary>
/// The current organisation's drivers and assignments, read through the tenant filter (SPEC 7.1 rule 2). Implemented in
/// Infrastructure.
/// </summary>
public interface IDrivers
{
    Task<(IReadOnlyList<DriverResponse> Items, int Total)> ListAsync(ListDriversRequest request, CancellationToken cancellationToken);

    Task<DriverDetailResponse?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The licence of the active driver linked to the signed-in user; null when there is none.</summary>
    Task<MyLicenceResponse?> MyLicenceAsync(CancellationToken cancellationToken);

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

    /// <param name="expiresOn">Null clears the date.</param>
    Task SetLicenceAsync(Guid id, DateOnly? expiresOn, uint rowVersion, CancellationToken cancellationToken);

    /// <summary>As <see cref="SetLicenceAsync"/>, for the active driver linked to the signed-in user.</summary>
    /// <exception cref="NotFoundException">The user has no such driver, or no longer.</exception>
    Task SetMyLicenceAsync(DateOnly? expiresOn, uint rowVersion, CancellationToken cancellationToken);

    /// <summary>Returns the assignment's ID.</summary>
    /// <param name="startDate">Null for today.</param>
    /// <exception cref="FieldInvalidException">The vehicle or the driver is archived, or the driver's licence has expired.</exception>
    /// <exception cref="AlreadyAssignedException">The driver is assigned to the vehicle now.</exception>
    /// <exception cref="AssignmentDateException">The date is outside FR-V4's rules.</exception>
    Task<Guid> AssignAsync(Guid vehicleId, Guid driverId, DateOnly? startDate, CancellationToken cancellationToken);

    /// <param name="endDate">Null for today.</param>
    /// <exception cref="ConflictException">It has ended already.</exception>
    /// <exception cref="AssignmentDateException">The date is outside FR-V4's rules.</exception>
    Task EndAsync(Guid assignmentId, DateOnly? endDate, CancellationToken cancellationToken);

    /// <summary>The signed-in user returns a vehicle assigned to them, today ("Vehicle log", task 1).</summary>
    /// <param name="readingKm">The last reading, added with it; null for none.</param>
    /// <exception cref="NotFoundException">No such assignment of the driver linked to the user.</exception>
    /// <exception cref="ConflictException">It has ended already.</exception>
    /// <exception cref="OdometerReadingTooLowException">The reading is lower than the latest; the assignment stays open.</exception>
    Task ReturnAsync(Guid assignmentId, int? readingKm, CancellationToken cancellationToken);
}

/// <summary>One driver and vehicle cannot have two open assignments (FR-V4). Returned as 409.</summary>
public sealed class AlreadyAssignedException() : Exception("This driver is already assigned to this vehicle.");
