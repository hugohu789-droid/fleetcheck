using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Files;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.LogEntries;

/// <summary>Reads entries through <see cref="VisibleVehicles.LogEntries"/>, which says whose they are and who sees them.</summary>
internal sealed class LogEntryQueries(
    FleetCheckDbContext db, VisibleVehicles visible, ICurrentUser currentUser, ICurrentTenant currentTenant, TimeProvider time) : ILogEntries
{
    public async Task<LogEntryListResponse> ListAsync(ListLogEntriesRequest request, CancellationToken cancellationToken)
    {
        var readable = LogEntryPermissions.Readable(currentUser);
        var type = ApiCodes.Parse<LogEntryType>(request.Type);
        var menu = ApiCodes.Parse<LogEntryMenu>(request.Menu);
        if (readable.Count == 0
            || (type is { } one && !readable.Contains(one))
            || (menu is { } page && !readable.Any(t => LogEntryTypes.MenuOf(t) == page)))
        {
            throw new ForbiddenException("Your roles do not let you see these entries.");
        }

        var entries = visible.LogEntries.AsNoTracking();
        if (request.VehicleId is { } vehicleId)
        {
            if (!await visible.Vehicles.AnyAsync(v => v.Id == vehicleId, cancellationToken))
            {
                throw new NotFoundException("Vehicle", vehicleId);
            }

            entries = entries.Where(e => e.VehicleId == vehicleId);
        }

        if (type is not null)
        {
            entries = entries.Where(e => e.Type == type);
        }

        if (menu is { } chosen)
        {
            // Costs is everything that cost something. LogEntries has left out what the caller may not read.
            var types = LogEntryTypes.Of(chosen);
            var withCosts = chosen == LogEntryMenu.Costs;
            entries = entries.Where(e => types.Contains(e.Type) || (withCosts && e.Amount != null));
        }

        if (request.From is { } from)
        {
            entries = entries.Where(e => e.Date >= from);
        }

        if (request.To is { } to)
        {
            entries = entries.Where(e => e.Date <= to);
        }

        if (ApiCodes.Parse<PaymentMethod>(request.PaymentMethod) is { } paymentMethod)
        {
            entries = entries.Where(e => e.PaymentMethod == paymentMethod);
        }

        // Entries with no amount come last either way. Ties go newest first, so the order is total and pages do not overlap.
        var sorted = request.Sort switch
        {
            "date" => entries.OrderBy(e => e.Date),
            "amount" => entries.OrderBy(e => e.Amount == null).ThenBy(e => e.Amount),
            "-amount" => entries.OrderBy(e => e.Amount == null).ThenByDescending(e => e.Amount),
            _ => entries.OrderByDescending(e => e.Date),
        };

        var currency = await db.CurrencyAsync(currentTenant, cancellationToken);
        var total = await entries.CountAsync(cancellationToken);
        var totalAmount = await entries.Where(e => e.Currency == currency).SumAsync(e => e.Amount, cancellationToken) ?? 0;
        var items = await ToResponsesAsync(
            sorted.ThenByDescending(e => e.Id).Skip((request.Page - 1) * request.PageSize).Take(request.PageSize), cancellationToken);
        return new LogEntryListResponse(items, total, request.Page, request.PageSize, totalAmount, currency);
    }

    public async Task<LogEntryResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        (await ToResponsesAsync(visible.LogEntries.AsNoTracking().Where(e => e.Id == id), cancellationToken)).SingleOrDefault()
        ?? throw new NotFoundException("Log entry", id);

    private async Task<IReadOnlyList<LogEntryResponse>> ToResponsesAsync(IQueryable<LogEntry> entries, CancellationToken cancellationToken)
    {
        var rows = await entries
            .Select(e => new
            {
                Entry = e,
                CreatedBy = EF.Property<Guid?>(e, AuditColumns.CreatedBy),
                CreatedAt = EF.Property<DateTimeOffset>(e, AuditColumns.CreatedAt),
                RowVersion = EF.Property<uint>(e, AuditColumns.RowVersion),
            })
            .ToListAsync(cancellationToken);

        var vehicleIds = rows.Select(r => r.Entry.VehicleId).Distinct().ToList();
        var plates = await visible.Vehicles.AsNoTracking()
            .Where(v => vehicleIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.Plate, cancellationToken);
        var recordIds = rows.Select(r => r.Entry.ComplianceRecordId).OfType<Guid>().ToList();
        var obligations = await visible.Records.AsNoTracking()
            .Where(r => recordIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.ObligationCode, cancellationToken);
        var userIds = rows.Select(r => r.CreatedBy).OfType<Guid>().Distinct().ToList();
        var people = await db.Set<AppUser>().AsNoTracking()
            .Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => new PersonResponse(u.Id, u.DisplayName), cancellationToken);
        var assignedToMe = await visible.AssignedToMe
            .Where(a => vehicleIds.Contains(a.VehicleId)).Select(a => a.VehicleId).ToListAsync(cancellationToken);

        var entryIds = rows.Select(r => (Guid?)r.Entry.Id).ToList();
        var files = (await visible.Attachments.AsNoTracking().Where(a => entryIds.Contains(a.LogEntryId)).OrderBy(a => a.Id).ToListAsync(cancellationToken))
            .ToLookup(a => a.LogEntryId!.Value); // Not null: filtered above.

        var now = time.GetUtcNow();
        return rows
            .Where(r => plates.ContainsKey(r.Entry.VehicleId)) // Unless it left the user's sight between the two queries.
            .Select(r =>
            {
                var e = r.Entry;
                var canChange = currentUser.Holds(LogEntryPermissions.Write(e.Type))
                    && (currentUser.Holds(Permissions.VehicleWrite)
                        || (LogEntryUpdates.IsOwnAndRecent(r.CreatedBy, r.CreatedAt, currentUser.UserId, now) && assignedToMe.Contains(e.VehicleId)));
                return new LogEntryResponse(
                    e.Id,
                    new AssignedVehicleResponse(e.VehicleId, plates[e.VehicleId]),
                    ApiCodes.Of(e.Type),
                    e.Date,
                    e.Amount,
                    e.GstAmount,
                    e.Currency,
                    ApiCodes.Of(e.PaymentMethod),
                    e.Supplier,
                    e.OdometerKm,
                    e.Notes,
                    e.Litres,
                    e.IsFullTank,
                    e.Kwh,
                    e.ChargingPlace is { } place ? ApiCodes.Of(place) : null,
                    e.Description,
                    e.NextServiceDate,
                    e.NextServiceKm,
                    e.Title,
                    e.ComplianceRecordId is { } record && obligations.TryGetValue(record, out var code) ? ApiCodes.Of(code) : null,
                    r.CreatedBy is { } by ? people.GetValueOrDefault(by) : null,
                    r.CreatedAt,
                    canChange,
                    files[e.Id].Select(f => f.ToResponse()).ToList(),
                    r.RowVersion);
            })
            .ToList();
    }
}
