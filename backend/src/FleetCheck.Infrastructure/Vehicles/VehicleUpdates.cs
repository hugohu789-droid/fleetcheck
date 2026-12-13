using FleetCheck.Application.Common;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Drivers;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Infrastructure.Vehicles;

/// <summary>
/// The vehicle writes of specs/vehicles.md, Demo v1, part 2. Every vehicle is loaded through the tenant filter
/// (SPEC 7.1 rule 3), so another organisation's vehicle is never loaded and gets the same 404 as a made-up ID (rule 7),
/// and nothing of it changes; so does a vehicle the user may not see (<see cref="VisibleVehicles"/>). New rows get the
/// organisation from the tenant scope (TenantOwnershipInterceptor).
/// </summary>
/// <remarks>
/// Edits and status changes use optimistic concurrency, as <c>UserUpdates</c>: the UPDATE matches the row version
/// (xmin), so a write that committed after the load makes it match nothing. Records and readings do not change the
/// vehicle row and take no row version; a reading locks the vehicle row (below) so two readings at once cannot both
/// pass the "not lower than the latest" check.
/// <para>Every change to the facts, records, readings or status recalculates the vehicle's due items and to-dos in the
/// same transaction (FR-C5, FR-R3; specs/compliance-engine.md and specs/todos.md, Demo v1), so the answer, the list
/// and the to-dos show the change at once.</para>
/// </remarks>
internal sealed partial class VehicleUpdates(
    FleetCheckDbContext db,
    VisibleVehicles visible,
    ComplianceRecalculation recalculation,
    ICurrentTenant currentTenant,
    IBusinessDate businessDate,
    TimeProvider time,
    ILogger<VehicleUpdates> logger) : IVehicleUpdates
{
    private const string _plateIndex = "ux_vehicle_tenant_id_plate";
    private const string _plateTaken = "This plate is already used by another vehicle of the organisation.";

    public async Task<Guid> CreateAsync(CreateVehicleRequest request, CancellationToken cancellationToken)
    {
        await visible.EnsureSeesAllAsync(cancellationToken);

        // The validator has checked every field is present and one of its codes.
        var vehicle = new Vehicle(
            request.Plate!,
            request.Vin,
            request.Make!,
            request.Model!,
            request.Year!.Value,
            request.JurisdictionCode!,
            Code<VehicleUse>(request.Use),
            request.GvmKg!.Value,
            Code<FuelType>(request.FuelType),
            request.FirstRegisteredNz,
            request.FirstRegisteredAnywhere,
            Code<OperationalStatus>(request.OperationalStatus));

        await EnsurePlateFreeAsync(vehicle.Plate, null, nameof(CreateVehicleRequest.Plate), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(vehicle);
        await SavePlateAsync(nameof(CreateVehicleRequest.Plate), cancellationToken);
        await recalculation.RecalculateAsync(vehicle.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return vehicle.Id;
    }

    public async Task UpdateAsync(Guid id, UpdateVehicleRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await LoadAsync(id, cancellationToken);

        // As validated: every field present and one of its codes.
        vehicle.UpdateFacts(
            request.Plate!,
            request.Vin,
            request.Make!,
            request.Model!,
            request.Year!.Value,
            request.JurisdictionCode!,
            Code<VehicleUse>(request.Use),
            request.GvmKg!.Value,
            Code<FuelType>(request.FuelType),
            request.FirstRegisteredNz,
            request.FirstRegisteredAnywhere);

        EnsureVersion(vehicle, request.RowVersion!.Value); // Required by the validator.
        await EnsurePlateFreeAsync(vehicle.Plate, vehicle.Id, nameof(UpdateVehicleRequest.Plate), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await SaveVersionedAsync(id, () => SavePlateAsync(nameof(UpdateVehicleRequest.Plate), cancellationToken));
        await recalculation.RecalculateAsync(vehicle.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ChangeStatusAsync(Guid id, ChangeVehicleStatusRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await LoadAsync(id, cancellationToken);
        var before = vehicle.OperationalStatus;

        // Not road legal (FR-V7) as of today, evaluated now rather than read from the stored items, which the daily
        // job may not have moved on yet.
        var items = await recalculation.EvaluateAsync(vehicle, cancellationToken);
        var notRoadLegal = ComplianceEngine.NotRoadLegal(items.Select(i => (i.Rule.Obligation, i.Status)));
        vehicle.ChangeOperationalStatus(Code<OperationalStatus>(request.OperationalStatus), notRoadLegal);

        EnsureVersion(vehicle, request.RowVersion!.Value); // Required by the validator.

        // Recalculated too: archiving a vehicle dismisses its open to-dos (specs/todos.md, Demo v1).
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await SaveVersionedAsync(id, () => db.SaveChangesAsync(cancellationToken));
        if (vehicle.OperationalStatus == OperationalStatus.Archived && before != OperationalStatus.Archived)
        {
            // Archiving ends the open assignments (FR-V4); one already archived has none, and its save locks no row. The save above holds the vehicle's row lock, which assigning
            // takes first (DriverUpdates): an assignment made before is found here, and one after finds it archived.
            var today = await OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);
            await db.EndOpenAssignmentsAsync(a => a.VehicleId == id, today, cancellationToken);
            await SaveVersionedAsync(id, () => db.SaveChangesAsync(cancellationToken));
        }

        await recalculation.RecalculateAsync(vehicle.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task AddRecordAsync(Guid id, AddComplianceRecordRequest request, CancellationToken cancellationToken)
    {
        // Loaded to answer 404 for a vehicle that is not this organisation's; the composite foreign key
        // (tenant_id, vehicle_id) would refuse such a record anyway (docs/database.md).
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vehicle = await LoadAsync(id, cancellationToken);

        // Asked under the lock, which ending an assignment takes too, as for a reading.
        await visible.LockAsync(id, cancellationToken);
        await visible.EnsureMayHandleAsync(id, cancellationToken);

        // A reading written on the paper today is the vehicle's reading now; an earlier one stays on the record only,
        // since a reading carries the time the server took it.
        if (request.OdometerKm is { } km && request.IssuedOn == await OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken))
        {
            try
            {
                db.Add(vehicle.NewReading(km, await visible.LatestReadingKmAsync(id, cancellationToken), time.GetUtcNow()));
            }
            catch (OdometerReadingTooLowException tooLow)
            {
                // Named after this form's own field.
                throw new FieldInvalidException(nameof(AddComplianceRecordRequest.OdometerKm), tooLow.Message);
            }
        }

        // As validated: a known code and an issue date.
        db.Add(new ComplianceRecord(
            vehicle.Id,
            Code<ObligationCode>(request.ObligationCode),
            request.IssuedOn!.Value,
            request.ExpiryDate,
            request.EndOdometerKm,
            request.CertificateNumber,
            request.Notes,
            request.Result is null ? InspectionResult.Passed : Code<InspectionResult>(request.Result),
            request.FailureReason,
            request.PlaceName,
            request.PlaceAddress,
            request.OdometerKm));
        await db.SaveChangesAsync(cancellationToken);
        await recalculation.RecalculateAsync(vehicle.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task AddReadingAsync(Guid id, AddOdometerReadingRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // A second reading of the same vehicle waits for the lock until this one commits, then reads it as the latest
        // (FR-V3a).
        var vehicle = await LoadAsync(id, cancellationToken);
        await visible.LockAsync(id, cancellationToken);
        await visible.EnsureMayHandleAsync(id, cancellationToken);
        var latest = await visible.LatestReadingKmAsync(id, cancellationToken);

        db.Add(vehicle.NewReading(request.ReadingKm!.Value, latest, time.GetUtcNow())); // Required by the validator.
        await db.SaveChangesAsync(cancellationToken);
        await recalculation.RecalculateAsync(vehicle.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Vehicle> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await visible.Vehicles.SingleOrDefaultAsync(v => v.Id == id, cancellationToken)
        ?? throw new NotFoundException("Vehicle", id);

    /// <summary>
    /// The version is compared even when nothing changed: a stale copy gets 409, where EF, seeing no change, would
    /// save nothing and answer 200. After this check the version EF matches on save (the one loaded) is the caller's.
    /// </summary>
    private void EnsureVersion(Vehicle vehicle, uint rowVersion)
    {
        if (db.Entry(vehicle).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion)
        {
            throw new ConflictException("Vehicle", vehicle.Id);
        }
    }

    private async Task SaveVersionedAsync(Guid id, Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write committed between the load and the save.
            LogConflict(logger, id);
            throw new ConflictException("Vehicle", id);
        }
    }

    /// <summary>A plate is unique in the organisation (stored upper case, so without case); another organisation may use it.</summary>
    private async Task EnsurePlateFreeAsync(string plate, Guid? exceptId, string field, CancellationToken cancellationToken)
    {
        if (await visible.IsPlateTakenAsync(plate, exceptId, cancellationToken))
        {
            throw new FieldInvalidException(field, _plateTaken);
        }
    }

    private async Task SavePlateAsync(string field, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: _plateIndex })
        {
            // Another vehicle took the plate between the check above and this save.
            throw new FieldInvalidException(field, _plateTaken);
        }
    }

    private static TEnum Code<TEnum>(string? code) where TEnum : struct, Enum =>
        ApiCodes.Parse<TEnum>(code) ?? throw new ArgumentException($"Unknown code {code}.", nameof(code));

    [LoggerMessage(Level = LogLevel.Information, Message = "Change of vehicle {VehicleId} refused: the row changed after it was read")]
    private static partial void LogConflict(ILogger logger, Guid vehicleId);
}
