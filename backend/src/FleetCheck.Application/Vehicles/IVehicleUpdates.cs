using FleetCheck.Application.Common;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Application.Vehicles;

/// <summary>
/// Changes to the current organisation's vehicles, through the tenant filter: another organisation's vehicle is
/// never loaded, so it gets the same 404 as a made-up ID (SPEC 7.1 rule 7). Implemented in Infrastructure.
/// Each method takes a request its validator has passed.
/// </summary>
public interface IVehicleUpdates
{
    /// <summary>Adds a vehicle to the current organisation; returns its ID.</summary>
    /// <exception cref="ForbiddenException">The caller sees only vehicles assigned to them, so not the one they would add.</exception>
    /// <exception cref="FieldInvalidException">The plate is already used in the organisation.</exception>
    Task<Guid> CreateAsync(CreateVehicleRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such vehicle in the current organisation.</exception>
    /// <exception cref="ConflictException">The vehicle changed since the caller read its row version.</exception>
    /// <exception cref="FieldInvalidException">The plate is another vehicle's of the organisation.</exception>
    Task UpdateAsync(Guid id, UpdateVehicleRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such vehicle in the current organisation.</exception>
    /// <exception cref="ConflictException">The vehicle changed since the caller read its row version.</exception>
    /// <exception cref="ReturnToServiceBlockedException">In service was asked for while the vehicle is not road legal.</exception>
    Task ChangeStatusAsync(Guid id, ChangeVehicleStatusRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such vehicle in the current organisation.</exception>
    /// <exception cref="ForbiddenException">
    /// The caller does not edit vehicles and this one is not assigned to them, or sent an amount and may not write costs.
    /// </exception>
    /// <exception cref="FieldInvalidException">
    /// Issued today with a reading lower than the vehicle's latest; or a failed inspection, or a record with an amount, issued
    /// in the future.
    /// </exception>
    Task AddRecordAsync(Guid id, AddComplianceRecordRequest request, CancellationToken cancellationToken);

    /// <summary>Adds what a record cost, as a log entry of it.</summary>
    /// <exception cref="NotFoundException">No such vehicle the caller may see, or no such record of it.</exception>
    /// <exception cref="ForbiddenException">The caller may not write costs, or does not edit vehicles and this one is not assigned to them.</exception>
    /// <exception cref="ConflictException">The record has a cost already.</exception>
    /// <exception cref="FieldInvalidException">The record is issued in the future.</exception>
    Task AddRecordCostAsync(Guid id, Guid recordId, AddRecordCostRequest request, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">No such vehicle in the current organisation.</exception>
    /// <exception cref="ForbiddenException">As for records.</exception>
    /// <exception cref="OdometerReadingTooLowException">The reading is lower than the vehicle's latest.</exception>
    Task AddReadingAsync(Guid id, AddOdometerReadingRequest request, CancellationToken cancellationToken);
}
