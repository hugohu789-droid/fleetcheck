using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FleetCheck.Infrastructure.Drivers;

/// <summary>
/// The writes of drivers and assignments (specs/vehicles.md, "Drivers and assignments"). Everything referred to is
/// loaded through the tenant filter (SPEC 7.1 rule 3), and the composite foreign keys back that in the database.
/// </summary>
/// <remarks>
/// Assigning and ending lock the vehicle's row, then the driver's. Archiving a driver locks the driver's row and
/// archiving a vehicle the vehicle's (<c>VehicleUpdates</c>), so each waits for the other: no assignment is left open on
/// an archived vehicle or driver. Every write that takes both takes the vehicle first, so two cannot wait for each other.
/// Archiving a vehicle and its driver at the same moment share only the assignment's row: the second finds it changed
/// and gets 409.
/// </remarks>
internal sealed partial class DriverUpdates(
    FleetCheckDbContext db,
    ICurrentTenant currentTenant,
    IBusinessDate businessDate,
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
        await LockVehicleAsync(vehicleId, cancellationToken);
        await LockDriverAsync(driverId, cancellationToken);

        // Read under both locks: neither can be archived, nor this pair assigned, before this commits.
        if (await db.Set<Vehicle>().AnyAsync(v => v.Id == vehicleId && v.OperationalStatus == OperationalStatus.Archived, cancellationToken))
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
        await LockVehicleAsync(pair.VehicleId, cancellationToken);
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

    // Found through the tenant filter first, then locked by its ID, now known to be this organisation's, so no lock is
    // ever taken on another organisation's row (as TodoQueries).
    private async Task LockVehicleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await db.Set<Vehicle>().AnyAsync(v => v.Id == id, cancellationToken))
        {
            throw new NotFoundException("Vehicle", id);
        }

        _ = await db.Set<Vehicle>().FromSql($"SELECT *, xmin FROM vehicle WHERE id = {id} FOR UPDATE")
            .AsNoTracking().Select(v => v.Id).SingleAsync(cancellationToken);
    }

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
