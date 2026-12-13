using FleetCheck.Application.Common;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Todos;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.LogEntries;

/// <summary>What the writes of entries, of compliance records and the recalculation share.</summary>
internal static class LogEntryRules
{
    // An organisation created before it had to name one; its vehicles are in New Zealand.
    private const string _defaultCurrency = "NZD";

    /// <summary>The vehicle's latest service by date, of two on one day the one entered last (UUID v7 keys are time-ordered).</summary>
    public static Task<NextService?> LatestServiceAsync(this IQueryable<LogEntry> entries, Guid vehicleId, CancellationToken cancellationToken) =>
        entries
            .Where(e => e.VehicleId == vehicleId && e.Type == LogEntryType.Service && e.Status == LogEntryStatus.Active)
            .OrderByDescending(e => e.Date)
            .ThenByDescending(e => e.Id)
            .Select(e => new NextService(e.NextServiceDate, e.NextServiceKm))
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>The current organisation's currency.</summary>
    public static async Task<string> CurrencyAsync(this FleetCheckDbContext db, ICurrentTenant currentTenant, CancellationToken cancellationToken)
    {
        // The tenant table is not tenant-owned; the row read is the current tenant's own (SPEC 7.1 rule 1).
        var tenantId = currentTenant.TenantId ?? throw new TenantContextMissingException();
        return await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.Currency).SingleAsync(cancellationToken) ?? _defaultCurrency;
    }

    /// <summary>
    /// The reading written on an entry or a record. Of today it is the vehicle's reading now, so it is added, by the rule
    /// of any reading (FR-V3a); an earlier one stays where it was written, since a reading carries the time the server took
    /// it. Call with the vehicle's row locked.
    /// </summary>
    /// <param name="field">The request's field, for the refusal.</param>
    /// <exception cref="FieldInvalidException">It is lower than the vehicle's latest.</exception>
    public static async Task AddReadingOfTodayAsync(
        this FleetCheckDbContext db, VisibleVehicles visible, Vehicle vehicle, int? readingKm, bool isToday, string field, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (readingKm is not { } km || !isToday)
        {
            return;
        }

        try
        {
            db.Add(vehicle.NewReading(km, await visible.LatestReadingKmAsync(vehicle.Id, cancellationToken), now));
        }
        catch (OdometerReadingTooLowException tooLow)
        {
            throw new FieldInvalidException(field, tooLow.Message);
        }
    }
}
