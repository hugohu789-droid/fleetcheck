using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Infrastructure.Drivers;

/// <summary>
/// The writes of drivers and assignments (specs/vehicles.md, "Drivers and assignments"). Everything referred to is
/// loaded through the tenant filter (SPEC 7.1 rule 3), and the composite foreign keys back that in the database.
/// </summary>
/// <remarks>
/// Assigning, ending and returning lock the vehicle's row, then the driver's. Archiving a driver locks the driver's row and
/// archiving a vehicle the vehicle's (<c>VehicleUpdates</c>), so each waits for the other: no assignment is left open on
/// an archived vehicle or driver. Every write that takes both takes the vehicle first, so two cannot wait for each other.
/// Archiving a vehicle and its driver at the same moment share only the assignment's row: the second finds it changed
/// and gets 409.
/// </remarks>
internal sealed partial class DriverUpdates(
    FleetCheckDbContext db,
    VisibleVehicles visible,
    ICurrentTenant currentTenant,
    ICurrentUser currentUser,
    IBusinessDate businessDate,
    ComplianceRecalculation recalculation,
    TimeProvider time,
    ILogger<DriverUpdates> logger) : IDriverUpdates
{
    private const string _userIndex = "ux_driver_tenant_id_user_id";
    private const string _userTaken = "This user is already linked to another driver.";

    public async Task<Guid> CreateAsync(string name, CancellationToken cancellationToken)
    {
        var driver = new Driver(name);
        db.Add(driver);
        await db.SaveChangesAsync(cancellationToken);
        LogWrite(logger, "created", driver.Id);
        return driver.Id;
    }

    public async Task RenameAsync(Guid id, string name, uint rowVersion, CancellationToken cancellationToken)
    {
        var driver = await LoadAsync(id, rowVersion, cancellationToken);
        driver.Rename(name);
        await SaveAsync(id, cancellationToken);
        LogWrite(logger, "renamed", id);
    }

    public async Task ArchiveAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockDriverAsync(id, cancellationToken);
        var driver = await LoadAsync(id, rowVersion, cancellationToken);
        driver.Archive();
        await db.EndOpenAssignmentsAsync(a => a.DriverId == id, await TodayAsync(cancellationToken), cancellationToken);
        await SaveAsync(id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogWrite(logger, "archived", id);
    }

    public async Task RestoreAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        var driver = await LoadAsync(id, rowVersion, cancellationToken);
        driver.Restore();
        await SaveAsync(id, cancellationToken);
        LogWrite(logger, "restored", id);
    }

    public async Task LinkAsync(Guid id, Guid? userId, uint rowVersion, CancellationToken cancellationToken)
    {
        var driver = await LoadAsync(id, rowVersion, cancellationToken);
        if (userId is not null)
        {
            // Another organisation's user is not found, and answered as one that does not exist.
            if (!await db.Set<AppUser>().AnyAsync(u => u.Id == userId, cancellationToken))
            {
                throw new FieldInvalidException(nameof(LinkDriverRequest.UserId), "There is no such user in the organisation.");
            }

            if (await db.Set<Driver>().AnyAsync(d => d.UserId == userId && d.Id != id, cancellationToken))
            {
                throw new FieldInvalidException(nameof(LinkDriverRequest.UserId), _userTaken);
            }
        }

        driver.LinkTo(userId);
        try
        {
            await SaveAsync(id, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: _userIndex })
        {
            // Linked to another driver between the check above and this save.
            throw new FieldInvalidException(nameof(LinkDriverRequest.UserId), _userTaken);
        }

        LogWrite(logger, userId is null ? "unlinked" : "linked", id);
    }

    public async Task<Guid> AssignAsync(Guid vehicleId, Guid driverId, DateOnly? startDate, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vehicleStatus = await visible.LockAsync(vehicleId, cancellationToken);
        await LockDriverAsync(driverId, cancellationToken);

        // Read under both locks: neither can be archived, nor this pair assigned, before this commits.
        if (vehicleStatus == OperationalStatus.Archived)
        {
            throw new FieldInvalidException(nameof(AssignVehicleRequest.VehicleId), "An archived vehicle cannot be assigned.");
        }

        if (await db.Set<Driver>().AnyAsync(d => d.Id == driverId && d.Status == DriverStatus.Archived, cancellationToken))
        {
            throw new FieldInvalidException(nameof(AssignVehicleRequest.DriverId), "An archived driver cannot be assigned.");
        }

        if (await db.Set<VehicleAssignment>().AnyAsync(a => a.VehicleId == vehicleId && a.DriverId == driverId && a.EndDate == null, cancellationToken))
        {
            throw new AlreadyAssignedException();
        }

        var today = await TodayAsync(cancellationToken);
        var assignment = new VehicleAssignment(vehicleId, driverId, startDate ?? today, today);
        db.Add(assignment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogAssignment(logger, "created", assignment.Id);
        return assignment.Id;
    }

    public async Task EndAsync(Guid assignmentId, DateOnly? endDate, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var pair = await db.Set<VehicleAssignment>().AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => new { a.VehicleId, a.DriverId })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Assignment", assignmentId);
        await visible.LockAsync(pair.VehicleId, cancellationToken);
        await LockDriverAsync(pair.DriverId, cancellationToken);

        // Read under the locks: ended meanwhile, by someone else or by archiving, is 409.
        var assignment = await db.Set<VehicleAssignment>().SingleAsync(a => a.Id == assignmentId, cancellationToken);
        if (assignment.EndDate is not null)
        {
            throw new ConflictException("Assignment", assignmentId);
        }

        var today = await TodayAsync(cancellationToken);
        assignment.End(endDate ?? today, today);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogAssignment(logger, "ended", assignmentId);
    }

    public async Task ReturnAsync(Guid assignmentId, int? readingKm, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var found = await Mine(assignmentId).AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Assignment", assignmentId);
        if (found.EndDate is not null)
        {
            throw new ConflictException("Assignment", assignmentId);
        }

        try
        {
            await visible.LockAsync(found.VehicleId, cancellationToken);
        }
        catch (NotFoundException)
        {
            // Ended since the read above, and with it the user's sight of the vehicle.
            throw new ConflictException("Assignment", assignmentId);
        }

        await LockDriverAsync(found.DriverId, cancellationToken);

        // Read under the locks, as in EndAsync; a driver unlinked from the user meanwhile is no longer theirs.
        var assignment = await Mine(assignmentId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Assignment", assignmentId);
        if (assignment.EndDate is not null)
        {
            throw new ConflictException("Assignment", assignmentId);
        }

        if (readingKm is { } km)
        {
            // Loaded before the assignment ends: after that a driver no longer sees the vehicle.
            var vehicle = await visible.Vehicles.SingleAsync(v => v.Id == found.VehicleId, cancellationToken);
            db.Add(vehicle.NewReading(km, await visible.LatestReadingKmAsync(vehicle.Id, cancellationToken), time.GetUtcNow()));
        }

        assignment.EndToday(await TodayAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        if (readingKm is not null)
        {
            await recalculation.RecalculateAsync(found.VehicleId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        LogAssignment(logger, "returned", assignmentId);
    }

    // The assignment, when it is one of the driver linked to the signed-in user, ended or not.
    private IQueryable<VehicleAssignment> Mine(Guid assignmentId)
    {
        var userId = currentUser.UserId;
        return db.Set<VehicleAssignment>().Where(a =>
            a.Id == assignmentId && userId != null && db.Set<Driver>().Any(d => d.Id == a.DriverId && d.UserId == userId));
    }

    // Found through the tenant filter first, then locked by its ID, as VisibleVehicles.LockAsync does for a vehicle.
    private async Task LockDriverAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Set<Driver>().AnyAsync(d => d.Id == id, cancellationToken))
        {
            throw new NotFoundException("Driver", id);
        }

        _ = await db.Set<Driver>().FromSql($"SELECT *, xmin FROM driver WHERE id = {id} FOR UPDATE")
            .AsNoTracking().Select(d => d.Id).SingleAsync(cancellationToken);
    }

    // The version is compared even when nothing changes, so a stale copy gets 409 (as VehicleUpdates).
    private async Task<Driver> LoadAsync(Guid id, uint rowVersion, CancellationToken cancellationToken)
    {
        var driver = await db.Set<Driver>().SingleOrDefaultAsync(d => d.Id == id, cancellationToken) ?? throw new NotFoundException("Driver", id);
        return db.Entry(driver).Property<uint>(AuditColumns.RowVersion).CurrentValue == rowVersion ? driver : throw new ConflictException("Driver", id);
    }

    private async Task SaveAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another write committed between the load and the save.
            throw new ConflictException("Driver", id);
        }
    }

    private Task<DateOnly> TodayAsync(CancellationToken cancellationToken) =>
        OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "Driver {DriverId} {Change}")]
    private static partial void LogWrite(ILogger logger, string change, Guid driverId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Vehicle assignment {AssignmentId} {Change}")]
    private static partial void LogAssignment(ILogger logger, string change, Guid assignmentId);
}
