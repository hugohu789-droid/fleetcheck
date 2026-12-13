using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FleetCheck.Infrastructure.LogEntries;

/// <summary>
/// The writes of specs/maintenance-and-usage.md, "Vehicle log", task 2. The vehicle and the entry are loaded through the
/// tenant filter (SPEC 7.1 rule 3) and <see cref="VisibleVehicles"/>, so another organisation's, and one the user may not
/// see, get the same 404 as a made-up ID.
/// </summary>
/// <remarks>
/// Each write takes the vehicle's row lock first, as records, readings and ending an assignment do: two readings cannot
/// both pass "not lower than the latest", and an assignment that ended meanwhile no longer counts. The to-do of the next
/// service follows in the same transaction (<see cref="ComplianceRecalculation"/>).
/// </remarks>
internal sealed partial class LogEntryUpdates(
    FleetCheckDbContext db,
    VisibleVehicles visible,
    ComplianceRecalculation recalculation,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant,
    IBusinessDate businessDate,
    TimeProvider time,
    ILogger<LogEntryUpdates> logger) : ILogEntryUpdates
{
    /// <summary>How long someone who does not edit vehicles may change their own entry.</summary>
    internal static readonly TimeSpan OwnChangeWindow = TimeSpan.FromDays(7);

    public async Task<Guid> CreateAsync(CreateLogEntryRequest request, CancellationToken cancellationToken)
    {
        var type = ApiCodes.Parse<LogEntryType>(request.Type)!.Value; // Checked by the validator, as the vehicle below.
        currentUser.EnsureMayWrite(type);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vehicleId = request.VehicleId!.Value;
        var vehicle = await visible.Vehicles.SingleOrDefaultAsync(v => v.Id == vehicleId, cancellationToken)
            ?? throw new NotFoundException("Vehicle", vehicleId);
        await visible.LockAsync(vehicleId, cancellationToken);
        await visible.EnsureMayHandleAsync(vehicleId, cancellationToken);

        var details = request.ToDetails();
        var today = await EnsureNotFutureAsync(details, cancellationToken);
        await db.AddReadingOfTodayAsync(
            visible, vehicle, details.OdometerKm, details.Date == today, nameof(CreateLogEntryRequest.OdometerKm), time.GetUtcNow(), cancellationToken);
        var entry = new LogEntry(vehicleId, type, details, await db.CurrencyAsync(currentTenant, cancellationToken));
        db.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await recalculation.RecalculateAsync(vehicleId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return entry.Id;
    }

    public async Task UpdateAsync(Guid id, UpdateLogEntryRequest request, CancellationToken cancellationToken) =>
        await ChangeAsync(
            id,
            request.RowVersion!.Value, // Required by the validator.
            async entry =>
            {
                var details = request.ToDetails();
                await EnsureNotFutureAsync(details, cancellationToken);
                if (entry.Type == LogEntryType.Compliance && details.Date != entry.Date)
                {
                    throw new FieldInvalidException(nameof(UpdateLogEntryRequest.Date), "The date is the compliance record's.");
                }

                if (details.Check(entry.Type) is [var (field, message), ..])
                {
                    throw new FieldInvalidException(field, message);
                }

                entry.Change(details);
            },
            cancellationToken);

    public Task RemoveAsync(Guid id, uint rowVersion, CancellationToken cancellationToken) =>
        ChangeAsync(
            id,
            rowVersion,
            entry =>
            {
                entry.Remove();
                return Task.CompletedTask;
            },
            cancellationToken);

    /// <summary>Whether the user added the entry, at most <see cref="OwnChangeWindow"/> ago.</summary>
    internal static bool IsOwnAndRecent(Guid? createdBy, DateTimeOffset createdAt, Guid? userId, DateTimeOffset now) =>
        userId is not null && createdBy == userId && now - createdAt <= OwnChangeWindow;

    private async Task ChangeAsync(Guid id, uint rowVersion, Func<LogEntry, Task> change, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vehicleId = await visible.LogEntries.Where(e => e.Id == id).Select(e => (Guid?)e.VehicleId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Log entry", id);
        await visible.LockAsync(vehicleId, cancellationToken);

        // Read again under the lock: it may have been changed or removed, or the vehicle returned, while this waited.
        var entry = await visible.LogEntries.SingleOrDefaultAsync(e => e.Id == id, cancellationToken) ?? throw new NotFoundException("Log entry", id);
        await EnsureMayChangeAsync(entry, cancellationToken);
        if (db.Entry(entry).Property<uint>(AuditColumns.RowVersion).CurrentValue != rowVersion)
        {
            LogConflict(logger, id);
            throw new ConflictException("Log entry", id);
        }

        await change(entry);
        await db.SaveChangesAsync(cancellationToken);
        await recalculation.RecalculateAsync(vehicleId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureMayChangeAsync(LogEntry entry, CancellationToken cancellationToken)
    {
        currentUser.EnsureMayWrite(entry.Type);
        if (currentUser.Holds(Permissions.VehicleWrite))
        {
            return;
        }

        var row = db.Entry(entry);
        if (!IsOwnAndRecent(
            row.Property<Guid?>(AuditColumns.CreatedBy).CurrentValue,
            row.Property<DateTimeOffset>(AuditColumns.CreatedAt).CurrentValue,
            currentUser.UserId,
            time.GetUtcNow()))
        {
            throw new ForbiddenException("You can change only your own entries, within 7 days of adding them.");
        }

        await visible.EnsureMayHandleAsync(entry.VehicleId, cancellationToken);
    }

    private async Task<DateOnly> EnsureNotFutureAsync(LogEntryDetails details, CancellationToken cancellationToken)
    {
        var today = await OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);
        return details.Date <= today
            ? today
            : throw new FieldInvalidException(nameof(ILogEntryFields.Date), "The date is today or earlier.");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Change of log entry {LogEntryId} refused: the row changed after it was read")]
    private static partial void LogConflict(ILogger logger, Guid logEntryId);
}
