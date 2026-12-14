using System.Data.Common;
using FleetCheck.Application.Common;
using FleetCheck.Application.Compliance;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Drivers;
using FleetCheck.Infrastructure.LogEntries;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.Compliance;

/// <summary>
/// Runs the compliance engine for vehicles of the current organisation, stores the result in <c>due_item</c> (FR-C5),
/// and brings the vehicle's to-dos in line with it, its failed inspections and its next service (<see cref="TodoRules"/>,
/// <see cref="FailedInspectionTodos"/>, <see cref="ServiceTodos"/>; FR-R1, FR-R3). Records are only read, so a
/// printed expiry is never changed (FR-C4a). The to-do of each driver's licence is kept here too (<see cref="LicenceTodos"/>),
/// as it changes with the day like the others.
/// </summary>
/// <remarks>
/// Each vehicle is recalculated with its row locked (<c>FOR UPDATE</c>), inside the caller's transaction or one of its
/// own, and its facts are read from the locked row. A write and the daily job, or two writes, recalculating the same
/// vehicle at once therefore take turns, and the one that waited works from the facts the other committed, not from a
/// copy read before it waited. Every read goes through the tenant filter; the lock is taken only on a vehicle already
/// found through it.
/// </remarks>
internal sealed partial class ComplianceRecalculation(
    FleetCheckDbContext db,
    ICurrentTenant currentTenant,
    IBusinessDate businessDate,
    TimeProvider time,
    ILogger<ComplianceRecalculation> logger) : IComplianceRecalculation
{
    public async Task RunDailyAsync(CancellationToken cancellationToken)
    {
        // As RefreshTokenCleanup: a database error is logged and the run goes on with the next organisation, so the
        // API keeps running when the database is down or not migrated yet. Any other exception is a defect.
        if (string.IsNullOrWhiteSpace(db.Database.GetConnectionString()))
        {
            LogNoConnectionString(logger);
            return;
        }

        List<Guid> tenantIds;
        try
        {
            // The tenant table is not tenant-owned, so listing the organisations needs no scope.
            tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            LogListFailed(logger, exception);
            return;
        }

        foreach (var tenantId in tenantIds)
        {
            using (TenantScope.For(tenantId))
            {
                try
                {
                    var count = await RecalculateOrganisationAsync(cancellationToken);
                    LogOrganisationRecalculated(logger, tenantId, count);
                }
                catch (Exception exception) when (IsDatabaseError(exception))
                {
                    LogOrganisationFailed(logger, tenantId, exception);
                }
                finally
                {
                    db.ChangeTracker.Clear();
                }
            }
        }
    }

    public async Task<int> RecalculateOrganisationAsync(CancellationToken cancellationToken)
    {
        var today = await TodayAsync(cancellationToken);
        var vehicleIds = await db.Set<Vehicle>().AsNoTracking().OrderBy(v => v.Id).Select(v => v.Id).ToListAsync(cancellationToken);
        foreach (var id in vehicleIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await RecalculateAsync(id, today, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            // One vehicle at a time in the tracker, so a large organisation does not hold every row.
            db.ChangeTracker.Clear();
        }

        var driverIds = await db.Set<Driver>().AsNoTracking().OrderBy(d => d.Id).Select(d => d.Id).ToListAsync(cancellationToken);
        foreach (var id in driverIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await RecalculateDriverAsync(id, today, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        return vehicleIds.Count;
    }

    /// <summary>
    /// Brings the to-do of a driver's licence in line with its date and saves it. Call inside a transaction, after the
    /// change that caused it is saved; the driver's row is locked, as a vehicle's is.
    /// </summary>
    /// <exception cref="NotFoundException">No such driver in the current organisation.</exception>
    public async Task RecalculateDriverAsync(Guid driverId, CancellationToken cancellationToken) =>
        await RecalculateDriverAsync(driverId, await TodayAsync(cancellationToken), cancellationToken);

    private async Task RecalculateDriverAsync(Guid driverId, DateOnly today, CancellationToken cancellationToken)
    {
        var driver = await db.LockDriverAsync(driverId, cancellationToken);
        var todos = await db.Set<Todo>()
            .Where(t => t.DriverId == driverId && t.Source == TodoSource.DriverLicence)
            .ToListAsync(cancellationToken);
        db.AddRange(LicenceTodos.Reconcile(driver, todos, today, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Recalculates one vehicle of the current organisation and saves its due items and to-dos. Call inside a
    /// transaction, after the change that caused it is saved.
    /// </summary>
    /// <exception cref="NotFoundException">No such vehicle in the current organisation.</exception>
    public async Task RecalculateAsync(Guid vehicleId, CancellationToken cancellationToken) =>
        await RecalculateAsync(vehicleId, await TodayAsync(cancellationToken), cancellationToken);

    /// <summary>The vehicle's due items as of today, from its saved facts, records and readings; nothing is stored.</summary>
    public async Task<IReadOnlyList<DueItemResult>> EvaluateAsync(Vehicle vehicle, CancellationToken cancellationToken) =>
        await EvaluateAsync(vehicle, await TodayAsync(cancellationToken), cancellationToken);

    private async Task RecalculateAsync(Guid vehicleId, DateOnly today, CancellationToken cancellationToken)
    {
        // Found through the tenant filter first, so the lock below is only ever taken on this organisation's row.
        if (!await db.Set<Vehicle>().AnyAsync(v => v.Id == vehicleId, cancellationToken))
        {
            throw new NotFoundException("Vehicle", vehicleId);
        }

        // The facts come from the locked row: FOR UPDATE waits for a write to the vehicle still in progress and then
        // returns the row as that write committed it (READ COMMITTED). Reading them before the lock would let a
        // recalculation that waited apply results built from the facts the write replaced.
        var vehicle = await db.Set<Vehicle>()
            .FromSql($"SELECT *, xmin FROM vehicle WHERE id = {vehicleId} FOR UPDATE")
            .AsNoTracking()
            .SingleAsync(cancellationToken);

        var results = await EvaluateAsync(vehicle, today, cancellationToken);
        var stored = await db.Set<DueItem>().Where(d => d.VehicleId == vehicle.Id).ToListAsync(cancellationToken);
        foreach (var result in results)
        {
            if (stored.SingleOrDefault(d => d.ObligationCode == result.Rule.Obligation) is { } item)
            {
                item.Apply(result);
            }
            else
            {
                db.Add(new DueItem(vehicle.Id, result));
            }
        }

        // An obligation that no longer applies (the fuel type or use changed) gives no item; its old one goes. Due
        // items are calculated, not business data, so they are deleted rather than archived (docs/database.md).
        db.RemoveRange(stored.Where(d => results.All(r => r.Rule.Obligation != d.ObligationCode)));

        // Under the same lock, so two recalculations of the vehicle cannot both open a to-do for one item.
        var todos = await db.Set<Todo>()
            .Where(t => t.VehicleId == vehicle.Id && t.Source == TodoSource.DueItem)
            .ToListAsync(cancellationToken);
        var archived = vehicle.OperationalStatus == OperationalStatus.Archived;
        db.AddRange(TodoRules.Reconcile(vehicle.Id, vehicle.Plate, archived, results, todos, today, time.GetUtcNow()));

        var inspections = await db.Set<ComplianceRecord>()
            .Where(r => r.VehicleId == vehicle.Id && (r.ObligationCode == ObligationCode.Wof || r.ObligationCode == ObligationCode.Cof))
            .OrderBy(r => r.Id)
            .Select(r => new InspectionFacts(
                r.ObligationCode, r.IssuedOn, r.Result == InspectionResult.Failed, EF.Property<DateTimeOffset>(r, AuditColumns.CreatedAt)))
            .ToListAsync(cancellationToken);
        var failedTodos = await db.Set<Todo>()
            .Where(t => t.VehicleId == vehicle.Id && t.Source == TodoSource.FailedInspection)
            .ToListAsync(cancellationToken);
        var applying = results.Select(r => r.Rule.Obligation).ToList();
        db.AddRange(FailedInspectionTodos.Reconcile(vehicle.Id, vehicle.Plate, archived, applying, inspections, failedTodos, time.GetUtcNow()));

        var nextService = await db.Set<LogEntry>().LatestServiceAsync(vehicle.Id, cancellationToken);
        var serviceTodos = await db.Set<Todo>()
            .Where(t => t.VehicleId == vehicle.Id && t.Source == TodoSource.Service)
            .ToListAsync(cancellationToken);
        var latestKm = await LatestReadingKmAsync(vehicle.Id, cancellationToken);
        db.AddRange(ServiceTodos.Reconcile(vehicle.Id, vehicle.Plate, archived, nextService, latestKm, serviceTodos, today, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<DueItemResult>> EvaluateAsync(Vehicle vehicle, DateOnly today, CancellationToken cancellationToken)
    {
        // In the order they were entered (UUID v7 keys are time-ordered): of two records issued the same day, the one
        // entered last counts (ComplianceEngine).
        var records = await db.Set<ComplianceRecord>()
            .AsNoTracking()
            .Where(r => r.VehicleId == vehicle.Id)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);

        var latestKm = await LatestReadingKmAsync(vehicle.Id, cancellationToken);
        return ComplianceEngine.Evaluate(VehicleFacts.Of(vehicle), records.Select(RecordFacts.Of).ToList(), latestKm, today);
    }

    // Lower readings are refused (FR-V3a), so the latest is also the highest.
    private Task<int?> LatestReadingKmAsync(Guid vehicleId, CancellationToken cancellationToken) =>
        db.Set<OdometerReading>()
            .Where(r => r.VehicleId == vehicleId)
            .OrderByDescending(r => r.RecordedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => (int?)r.ReadingKm)
            .FirstOrDefaultAsync(cancellationToken);

    private Task<DateOnly> TodayAsync(CancellationToken cancellationToken) =>
        OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);

    // As RefreshTokenCleanup: what the database returned or a failed save, and a connection failure wrapped by Npgsql.
    private static bool IsDatabaseError(Exception exception) =>
        exception is DbException or DbUpdateException || exception is InvalidOperationException { InnerException: DbException };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Due items not recalculated: no database connection string")]
    private static partial void LogNoConnectionString(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Due items not recalculated: the organisations could not be listed")]
    private static partial void LogListFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Due items of organisation {TenantId} recalculated for {VehicleCount} vehicles")]
    private static partial void LogOrganisationRecalculated(ILogger logger, Guid tenantId, int vehicleCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Due items of organisation {TenantId} not recalculated")]
    private static partial void LogOrganisationFailed(ILogger logger, Guid tenantId, Exception exception);
}
