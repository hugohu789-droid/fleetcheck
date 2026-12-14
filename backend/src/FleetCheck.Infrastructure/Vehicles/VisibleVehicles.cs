using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.LogEntries;
using FleetCheck.Domain.Attachments;
using FleetCheck.Domain.Authorization;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.LogEntries;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Vehicles;

/// <summary>
/// The one answer to "which vehicles may this user see" (specs/roles-and-permissions.md, 3.6): all of the organisation's
/// when one of their active roles has scope <see cref="VehicleScope.All"/>, otherwise those now assigned to their driver.
/// Everything read for a screen about vehicles starts from a property here; an architecture test
/// (<c>VehicleScopeTests</c>) lists the few classes that may read those tables directly, and why.
/// </summary>
/// <remarks>
/// The roles and assignments are part of each query, so they are read from the database every time and not from the access
/// token: a changed scope or an ended assignment counts from the next request. Every table here is tenant-owned, so the
/// tenant filter applies as everywhere (SPEC 7.1 rule 2). Nobody signed in, or a platform user, sees nothing.
/// <para>No query here uses <c>AsNoTracking</c>: inside a filter it would turn tracking off for the whole query, also for
/// a write that loads its vehicle or to-do from here. A caller that only reads adds it.</para>
/// </remarks>
internal sealed partial class VisibleVehicles(FleetCheckDbContext db, ICurrentUser currentUser, ILogger<VisibleVehicles> logger)
{
    private readonly Guid? _userId = currentUser.UserId;

    public IQueryable<Vehicle> Vehicles
    {
        get
        {
            var all = AllVehiclesRoles;
            var mine = AssignedToMe;
            return db.Set<Vehicle>().Where(v => all.Any() || mine.Any(a => a.VehicleId == v.Id));
        }
    }

    public IQueryable<DueItem> DueItems
    {
        get
        {
            var vehicles = Vehicles;
            return db.Set<DueItem>().Where(d => vehicles.Any(v => v.Id == d.VehicleId));
        }
    }

    public IQueryable<ComplianceRecord> Records
    {
        get
        {
            var vehicles = Vehicles;
            return db.Set<ComplianceRecord>().Where(r => vehicles.Any(v => v.Id == r.VehicleId));
        }
    }

    public IQueryable<OdometerReading> Readings
    {
        get
        {
            var vehicles = Vehicles;
            return db.Set<OdometerReading>().Where(r => vehicles.Any(v => v.Id == r.VehicleId));
        }
    }

    /// <summary>The to-dos of the vehicles, and of the licences, the user may see; each has one or the other.</summary>
    public IQueryable<Todo> Todos
    {
        get
        {
            var vehicles = Vehicles;
            var licences = DriversWithVisibleLicence;
            return db.Set<Todo>().Where(t => vehicles.Any(v => v.Id == t.VehicleId) || licences.Any(d => d.Id == t.DriverId));
        }
    }

    /// <summary>
    /// The drivers whose licence date the user may see (specs/vehicles.md, "Driver licences and their reminder"): all for
    /// whoever edits drivers, or reads them with a role that covers all vehicles; for anyone else only their own. Seeing a
    /// driver's name on a vehicle is not enough.
    /// </summary>
    public IQueryable<Driver> DriversWithVisibleLicence
    {
        get
        {
            var writes = currentUser.Holds(Permissions.DriverWrite);
            var reads = currentUser.Holds(Permissions.DriverRead);
            var all = AllVehiclesRoles;
            return db.Set<Driver>().Where(d =>
                writes
                || (reads && all.Any())
                || (_userId != null && d.UserId == _userId && d.Status == DriverStatus.Active));
        }
    }

    /// <summary>Whether that is every driver of the organisation, as the dashboard's count of licences needs.</summary>
    public async Task<bool> SeesAllLicencesAsync(CancellationToken cancellationToken) =>
        currentUser.Holds(Permissions.DriverWrite)
        || (currentUser.Holds(Permissions.DriverRead) && await AllVehiclesRoles.AnyAsync(cancellationToken));

    /// <summary>The active driver linked to the user, if any.</summary>
    public IQueryable<Driver> MyDriver =>
        db.Set<Driver>().Where(d => _userId != null && d.UserId == _userId && d.Status == DriverStatus.Active);

    /// <summary>Closing a licence's to-do: the driver themself, or whoever edits drivers.</summary>
    /// <exception cref="ForbiddenException">The user may only see it.</exception>
    public async Task EnsureMayHandleLicenceAsync(Guid driverId, CancellationToken cancellationToken)
    {
        if (!currentUser.Holds(Permissions.DriverWrite) && !await MyDriver.AnyAsync(d => d.Id == driverId, cancellationToken))
        {
            throw new ForbiddenException("This is another driver's licence.");
        }
    }

    /// <summary>
    /// The log entries the user may see (specs/maintenance-and-usage.md, "Vehicle log", task 2): not removed, of a type
    /// they may read, on a vehicle they see; and only the ones they added themselves when all their roles are limited to
    /// assigned vehicles, so a driver does not read what a colleague paid.
    /// </summary>
    public IQueryable<LogEntry> LogEntries
    {
        get
        {
            var vehicles = Vehicles;
            var all = AllVehiclesRoles;
            var types = LogEntryPermissions.Readable(currentUser);
            return db.Set<LogEntry>().Where(e =>
                e.Status == LogEntryStatus.Active
                && types.Contains(e.Type)
                && vehicles.Any(v => v.Id == e.VehicleId)
                && (all.Any() || EF.Property<Guid?>(e, AuditColumns.CreatedBy) == _userId));
        }
    }

    /// <summary>The files, not removed, of the log entries, compliance records and vehicles the user may see.</summary>
    public IQueryable<Attachment> Attachments
    {
        get
        {
            var entries = LogEntries;
            var records = Records;
            var vehicles = Vehicles;
            return db.Set<Attachment>().Where(a =>
                a.Status == AttachmentStatus.Active
                && (entries.Any(e => e.Id == a.LogEntryId) || records.Any(r => r.Id == a.ComplianceRecordId) || vehicles.Any(v => v.Id == a.VehicleId)));
        }
    }

    /// <summary>
    /// What the vehicle's latest service says of the next one; null with no service. Everyone who sees the vehicle sees
    /// these two limits, whoever added the entry: they are about the vehicle, and its to-do says them too.
    /// </summary>
    public Task<NextService?> NextServiceAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var vehicles = Vehicles;
        return db.Set<LogEntry>().Where(e => vehicles.Any(v => v.Id == e.VehicleId)).LatestServiceAsync(vehicleId, cancellationToken);
    }

    /// <summary>
    /// The vehicle's records that have a cost, whoever added it: a record has one at most, so someone who may not see a
    /// colleague's is not offered to add another.
    /// </summary>
    public async Task<HashSet<Guid>> RecordsWithCostAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var vehicles = Vehicles;
        return await db.Set<LogEntry>()
            .Where(e => e.VehicleId == vehicleId && e.Status == LogEntryStatus.Active && e.ComplianceRecordId != null && vehicles.Any(v => v.Id == e.VehicleId))
            .Select(e => e.ComplianceRecordId!.Value) // Not null: filtered above.
            .ToHashSetAsync(cancellationToken);
    }

    /// <summary>The drivers' assignments, past and current, to the vehicles the user may see.</summary>
    public IQueryable<VehicleAssignment> Assignments
    {
        get
        {
            var vehicles = Vehicles;
            return db.Set<VehicleAssignment>().Where(a => vehicles.Any(v => v.Id == a.VehicleId));
        }
    }

    /// <summary>The open assignments to the active driver linked to the user: their "assigned vehicles" (FR-V4).</summary>
    public IQueryable<VehicleAssignment> AssignedToMe =>
        db.Set<VehicleAssignment>().Where(a =>
            a.EndDate == null
            && _userId != null
            && db.Set<Driver>().Any(d => d.Id == a.DriverId && d.UserId == _userId && d.Status == DriverStatus.Active));

    /// <summary>
    /// Locks the vehicle's row until the transaction ends. It is found among the visible ones first, then locked by its
    /// ID, now known to be this organisation's, so no lock is ever taken on another organisation's row.
    /// </summary>
    /// <returns>Its status, which cannot change before the transaction ends.</returns>
    /// <exception cref="NotFoundException">No such vehicle the user may see.</exception>
    public async Task<OperationalStatus> LockAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await Vehicles.AnyAsync(v => v.Id == id, cancellationToken))
        {
            throw new NotFoundException("Vehicle", id);
        }

        return await db.Set<Vehicle>().FromSql($"SELECT *, xmin FROM vehicle WHERE id = {id} FOR UPDATE")
            .AsNoTracking().Select(v => v.OperationalStatus).SingleAsync(cancellationToken);
    }

    /// <summary>
    /// Whether a vehicle of the organisation other than <paramref name="exceptId"/> has the plate. The whole
    /// organisation's, seen or not: plates are unique in it.
    /// </summary>
    public Task<bool> IsPlateTakenAsync(string plate, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Set<Vehicle>().AnyAsync(v => v.Plate == plate && v.Id != exceptId, cancellationToken);

    /// <summary>
    /// Adds a reading, not yet saved; one lower than the latest is refused and logged (FR-V3a). Call with the vehicle's
    /// row locked.
    /// </summary>
    /// <exception cref="OdometerReadingTooLowException">It is lower than the latest.</exception>
    public async Task AddReadingAsync(Vehicle vehicle, int readingKm, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var latest = await LatestReadingKmAsync(vehicle.Id, cancellationToken);
        try
        {
            db.Add(vehicle.NewReading(readingKm, latest, now));
        }
        catch (OdometerReadingTooLowException tooLow)
        {
            LogReadingTooLow(logger, vehicle.Id, readingKm, tooLow.LatestReadingKm);
            throw;
        }
    }

    /// <summary>
    /// The vehicle's latest reading, which a new one may not go below (FR-V3a); null when it has none. Not filtered by
    /// what the user sees: were their assignment to end meanwhile, the check would find no reading and let any through.
    /// Lower readings are refused, so the latest is also the highest; the order is the one the vehicle page shows.
    /// </summary>
    private Task<int?> LatestReadingKmAsync(Guid vehicleId, CancellationToken cancellationToken) =>
        db.Set<OdometerReading>()
            .Where(r => r.VehicleId == vehicleId)
            .OrderByDescending(r => r.RecordedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => (int?)r.ReadingKm)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Records, readings (specs/vehicles.md, "Drivers and assignments") and closing to-dos (3.6): whoever edits vehicles
    /// does so for any vehicle they see; anyone else only for a vehicle assigned to them now. By permission, not role, so
    /// it holds for an organisation's own roles too.
    /// </summary>
    /// <exception cref="ForbiddenException">The vehicle is not assigned to the user.</exception>
    public async Task EnsureMayHandleAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        if (!currentUser.Holds(Permissions.VehicleWrite) && !await AssignedToMe.AnyAsync(a => a.VehicleId == vehicleId, cancellationToken))
        {
            throw new ForbiddenException("This vehicle is not assigned to you.");
        }
    }

    /// <summary>
    /// Changing or removing an entry, and its files: whoever may write its type and edits vehicles; anyone else only their
    /// own, within <see cref="LogEntryUpdates.OwnChangeWindow"/>, on a vehicle still assigned to them.
    /// </summary>
    /// <param name="entry">Loaded, and tracked, from <see cref="LogEntries"/>.</param>
    /// <exception cref="ForbiddenException">The user may not change it.</exception>
    public async Task EnsureMayChangeAsync(LogEntry entry, DateTimeOffset now, CancellationToken cancellationToken)
    {
        currentUser.EnsureMayWrite(entry.Type);
        if (currentUser.Holds(Permissions.VehicleWrite))
        {
            return;
        }

        var row = db.Entry(entry);
        if (!LogEntryUpdates.IsOwnAndRecent(
            row.Property<Guid?>(AuditColumns.CreatedBy).CurrentValue,
            row.Property<DateTimeOffset>(AuditColumns.CreatedAt).CurrentValue,
            _userId,
            now))
        {
            throw new ForbiddenException("You can change only your own entries, within 7 days of adding them.");
        }

        await EnsureMayHandleAsync(entry.VehicleId, cancellationToken);
    }

    /// <summary>
    /// For adding a vehicle: someone limited to assigned vehicles could not see the one they add. Their roles may not hold
    /// <c>vehicle:write</c>, but an access token from before their roles changed still does, for at most 15 minutes.
    /// </summary>
    /// <exception cref="ForbiddenException">No active role of the user covers all vehicles.</exception>
    public async Task EnsureSeesAllAsync(CancellationToken cancellationToken)
    {
        if (!await AllVehiclesRoles.AnyAsync(cancellationToken))
        {
            throw new ForbiddenException("Your roles cover only vehicles assigned to you, so you cannot add one.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Odometer reading of vehicle {VehicleId} refused: {ReadingKm} km is lower than the latest, {LatestReadingKm} km")]
    private static partial void LogReadingTooLow(ILogger logger, Guid vehicleId, int readingKm, int latestReadingKm);

    // A disabled role grants nothing, its scope included (as the permissions, UserAccounts.GetGrantsAsync).
    private IQueryable<OrganisationRole> AllVehiclesRoles =>
        db.Set<OrganisationRole>().Where(r =>
            r.Status == OrganisationRoleStatus.Active
            && r.VehicleScope == VehicleScope.All
            && db.Set<UserRole>().Any(u => u.AppUserId == _userId && u.OrganisationRoleId == r.Id));
}
