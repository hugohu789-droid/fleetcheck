using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Files;
using FleetCheck.Application.LogEntries;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Attachments;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.LogEntries;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Files;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Vehicles;

/// <summary>
/// Every query here runs through the tenant filter (SPEC 7.1 rule 2): <c>vehicle</c>, <c>compliance_record</c>,
/// <c>odometer_reading</c> and <c>due_item</c> are tenant-owned, so another organisation's vehicles are neither
/// listed, counted nor found. They start from <see cref="VisibleVehicles"/>, so neither is a vehicle the user may not see.
/// </summary>
/// <remarks>
/// The compliance status, not road legal and the next due item are worked out from the stored due items
/// (specs/compliance-engine.md, Demo v1), in the database, so the list can filter and sort on them.
/// </remarks>
internal sealed class VehicleQueries(
    FleetCheckDbContext db,
    VisibleVehicles visible,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant,
    IBusinessDate businessDate,
    IFileStore fileStore) : IVehicles
{
    // The latest readings shown on the vehicle page (specs/vehicles.md, Demo v1, part 1).
    private const int _readingsShown = 20;

    public async Task<(IReadOnlyList<VehicleSummaryResponse> Items, int Total)> ListAsync(ListVehiclesRequest request, CancellationToken cancellationToken)
    {
        var vehicles = visible.Vehicles.AsNoTracking();

        // Archived vehicles are left out unless asked for.
        var status = ApiCodes.Parse<OperationalStatus>(request.OperationalStatus);
        vehicles = status is { } wanted
            ? vehicles.Where(v => v.OperationalStatus == wanted)
            : vehicles.Where(v => v.OperationalStatus != OperationalStatus.Archived);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = LikePattern.Containing(request.Search);
            vehicles = vehicles.Where(v =>
                EF.Functions.ILike(v.Plate, pattern, LikePattern.Escape)
                || EF.Functions.ILike(v.Make, pattern, LikePattern.Escape)
                || EF.Functions.ILike(v.Model, pattern, LikePattern.Escape));
        }

        var mine = visible.AssignedToMe;
        if (request.AssignedToMe == true)
        {
            vehicles = vehicles.Where(v => mine.Any(a => a.VehicleId == v.Id));
        }

        // Rank is the vehicle's compliance status as a number, worst highest (ComplianceEngine.VehicleStatus): any
        // overdue item 3, else due soon 2, else missing data (unknown) 1, else ok 0, which a vehicle with no items is.
        var items = visible.DueItems.AsNoTracking();
        var query = vehicles.Select(v => new
        {
            Vehicle = v,
            Rank = items.Any(d => d.VehicleId == v.Id && d.Status == DueItemStatus.Overdue) ? 3
                : items.Any(d => d.VehicleId == v.Id && d.Status == DueItemStatus.DueSoon) ? 2
                : items.Any(d => d.VehicleId == v.Id && d.Status == DueItemStatus.MissingData) ? 1
                : 0,
            NotRoadLegal = items.Any(d => d.VehicleId == v.Id
                && d.Status == DueItemStatus.Overdue
                && (d.ObligationCode == ObligationCode.Rego || d.ObligationCode == ObligationCode.Wof || d.ObligationCode == ObligationCode.Cof)),
            NextDueDate = items.Where(d => d.VehicleId == v.Id).Min(d => d.DueDate),
        });

        if (ApiCodes.Parse<ComplianceStatus>(request.ComplianceStatus) is { } compliance)
        {
            var rank = Rank(compliance);
            query = query.Where(r => r.Rank == rank);
        }

        if (request.NotRoadLegal == true)
        {
            query = query.Where(r => r.NotRoadLegal);
        }

        // Each sort ends with the plate, unique in the organisation, so the order is total and pages neither overlap
        // nor skip a vehicle. Vehicles with no next due date come last either way (specs/vehicles.md, 7.2).
        var descending = request.Sort.StartsWith('-');
        query = request.Sort.TrimStart('-') switch
        {
            "nextDueDate" => descending
                ? query.OrderBy(r => r.NextDueDate == null).ThenByDescending(r => r.NextDueDate).ThenBy(r => r.Vehicle.Plate)
                : query.OrderBy(r => r.NextDueDate == null).ThenBy(r => r.NextDueDate).ThenBy(r => r.Vehicle.Plate),
            "complianceStatus" => descending
                ? query.OrderByDescending(r => r.Rank).ThenBy(r => r.Vehicle.Plate)
                : query.OrderBy(r => r.Rank).ThenBy(r => r.Vehicle.Plate),
            _ => descending ? query.OrderByDescending(r => r.Vehicle.Plate) : query.OrderBy(r => r.Vehicle.Plate),
        };

        // The count and the page are two queries with no transaction between them, as for users: a vehicle added in
        // between can make the total one off for that answer.
        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .Skip((request.Page - 1) * request.PageSize) // The validator keeps this within an int.
            .Take(request.PageSize)
            .Select(r => new
            {
                r.Vehicle.Id,
                r.Vehicle.Plate,
                r.Vehicle.Make,
                r.Vehicle.Model,
                r.Vehicle.Year,
                r.Vehicle.JurisdictionCode,
                r.Vehicle.OperationalStatus,
                r.Rank,
                r.NotRoadLegal,
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.Id).ToList();
        var pageItems = await items.Where(d => ids.Contains(d.VehicleId)).ToListAsync(cancellationToken);
        var drivers = await DriversOfAsync(ids, cancellationToken);
        var assignedToMe = await mine.Where(a => ids.Contains(a.VehicleId)).Select(a => a.VehicleId).ToListAsync(cancellationToken);
        var photos = await PhotosOfAsync(ids, cancellationToken);

        // The latest reading of each, chosen as FindAsync orders them.
        var latestKm = await visible.Readings.AsNoTracking()
            .Where(r => ids.Contains(r.VehicleId))
            .GroupBy(r => r.VehicleId)
            .Select(g => g.OrderByDescending(r => r.RecordedAt).ThenByDescending(r => r.Id).First())
            .ToDictionaryAsync(r => r.VehicleId, r => (int?)r.ReadingKm, cancellationToken);
        var summaries = rows
            .Select(v => new VehicleSummaryResponse(
                v.Id,
                v.Plate,
                v.Make,
                v.Model,
                v.Year,
                v.JurisdictionCode,
                ApiCodes.Of(v.OperationalStatus),
                ApiCodes.Of(Status(v.Rank)),
                v.NotRoadLegal,
                NextDue(pageItems.Where(d => d.VehicleId == v.Id)),
                NextDueDistance(pageItems.Where(d => d.VehicleId == v.Id), latestKm.GetValueOrDefault(v.Id)),
                drivers[v.Id].ToList(),
                assignedToMe.Contains(v.Id),
                photos[v.Id].FirstOrDefault()?.Id))
            .ToList();
        return (summaries, total);
    }

    public async Task<VehicleResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var vehicle = await visible.Vehicles
            .AsNoTracking()
            .Where(v => v.Id == id)
            .Select(v => new { Vehicle = v, RowVersion = EF.Property<uint>(v, AuditColumns.RowVersion) })
            .SingleOrDefaultAsync(cancellationToken);
        if (vehicle is null)
        {
            return null;
        }

        // Newest issue date first; records issued the same day, newest entered first (UUID v7 keys are time-ordered).
        var records = await visible.Records
            .AsNoTracking()
            .Where(r => r.VehicleId == id)
            .OrderByDescending(r => r.IssuedOn)
            .ThenByDescending(r => r.Id)
            .Select(r => new { Record = r, AddedBy = EF.Property<Guid?>(r, AuditColumns.CreatedBy), AddedAt = EF.Property<DateTimeOffset>(r, AuditColumns.CreatedAt) })
            .ToListAsync(cancellationToken);
        var readings = await visible.Readings
            .AsNoTracking()
            .Where(r => r.VehicleId == id)
            .OrderByDescending(r => r.RecordedAt)
            .ThenByDescending(r => r.Id)
            .Take(_readingsShown)
            .Select(r => new { Reading = r, AddedBy = EF.Property<Guid?>(r, AuditColumns.CreatedBy) })
            .ToListAsync(cancellationToken);
        var adders = records.Select(r => r.AddedBy).Concat(readings.Select(r => r.AddedBy)).OfType<Guid>().Distinct().ToList();
        var people = await db.Set<AppUser>().AsNoTracking()
            .Where(u => adders.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new PersonResponse(u.Id, u.DisplayName), cancellationToken);
        PersonResponse? Person(Guid? userId) => userId is { } user ? people.GetValueOrDefault(user) : null;

        // What a record cost, for who may see its entry.
        var costs = await visible.LogEntries.AsNoTracking()
            .Where(e => e.VehicleId == id && e.ComplianceRecordId != null)
            .ToDictionaryAsync(e => e.ComplianceRecordId!.Value, cancellationToken); // Not null: filtered above.
        var recordIds = records.Select(r => (Guid?)r.Record.Id).ToList();
        var files = (await visible.Attachments.AsNoTracking().Where(a => recordIds.Contains(a.ComplianceRecordId)).OrderBy(a => a.Id).ToListAsync(cancellationToken))
            .ToLookup(a => a.ComplianceRecordId!.Value); // As above.
        var nextService = await visible.NextServiceAsync(id, cancellationToken);

        // Ordered as the engine lists them: registration first, then WoF or CoF, then RUC.
        var dueItems = await visible.DueItems
            .AsNoTracking()
            .Where(d => d.VehicleId == id)
            .ToListAsync(cancellationToken);
        dueItems = dueItems.OrderBy(d => DisplayOrder(d.ObligationCode)).ToList();

        var drivers = await DriversOfAsync([id], cancellationToken);
        var photos = await PhotosOfAsync([id], cancellationToken);

        // At most one: a user is linked to one driver, who has one open assignment of a vehicle.
        var myAssignmentId = await visible.AssignedToMe.Where(a => a.VehicleId == id).Select(a => (Guid?)a.Id).SingleOrDefaultAsync(cancellationToken);

        // The rules of VehicleUpdates.AddRecordCostAsync, so the button is there only when adding works.
        var withCost = await visible.RecordsWithCostAsync(id, cancellationToken);
        var today = await OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);
        var addsCosts = currentUser.Holds(LogEntryPermissions.Write(LogEntryType.Compliance))
            && (currentUser.Holds(Permissions.VehicleWrite) || myAssignmentId is not null);
        bool CanAddCost(ComplianceRecord r) => addsCosts && r.IssuedOn <= today && !withCost.Contains(r.Id);

        var v = vehicle.Vehicle;
        var readingResponses = readings.Select(r => ToResponse(r.Reading, Person(r.AddedBy))).ToList();
        return new VehicleResponse(
            v.Id,
            v.Plate,
            v.Make,
            v.Model,
            v.Year,
            v.JurisdictionCode,
            ApiCodes.Of(v.OperationalStatus),
            ApiCodes.Of(ComplianceEngine.VehicleStatus(dueItems.Select(d => d.Status))),
            ComplianceEngine.NotRoadLegal(dueItems.Select(d => (d.ObligationCode, d.Status))),
            NextDue(dueItems),
            drivers[id].ToList(),
            myAssignmentId is not null,
            v.Vin,
            ApiCodes.Of(v.Use),
            v.GvmKg,
            ApiCodes.Of(v.FuelType),
            v.FirstRegisteredNz,
            v.FirstRegisteredAnywhere,
            readingResponses.FirstOrDefault(),
            dueItems.Select(ToResponse).ToList(),
            records.Select(r => ToResponse(r.Record, Person(r.AddedBy), r.AddedAt, costs.GetValueOrDefault(r.Record.Id), CanAddCost(r.Record), files[r.Record.Id])).ToList(),
            readingResponses,
            myAssignmentId,
            nextService?.Date,
            nextService?.Km,
            photos[id].ToList(),
            vehicle.RowVersion);
    }

    // Each vehicle's own photos, oldest first (UUID v7 keys are time-ordered): the first is the main one.
    private async Task<ILookup<Guid, FileResponse>> PhotosOfAsync(List<Guid> vehicleIds, CancellationToken cancellationToken)
    {
        var photos = fileStore.IsEnabled
            ? await visible.Attachments.AsNoTracking()
                .Where(a => a.VehicleId != null && vehicleIds.Contains(a.VehicleId.Value))
                .OrderBy(a => a.Id)
                .ToListAsync(cancellationToken)
            : []; // None could be opened.
        return photos.ToLookup(a => a.VehicleId!.Value, a => a.ToResponse()); // Not null: filtered above.
    }

    // The drivers assigned to each vehicle now, by name.
    private async Task<ILookup<Guid, AssignedDriverResponse>> DriversOfAsync(List<Guid> vehicleIds, CancellationToken cancellationToken)
    {
        var licences = visible.DriversWithVisibleLicence;
        var today = await OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);
        var assigned = await visible.Assignments.AsNoTracking()
            .Where(a => a.EndDate == null && vehicleIds.Contains(a.VehicleId))
            .Join(db.Set<Driver>(), a => a.DriverId, d => d.Id, (a, d) => new
            {
                a.VehicleId,
                d.Id,
                d.Name,
                LicenceExpired = licences.Any(l => l.Id == d.Id && l.LicenceExpiresOn < today),
            })
            .OrderBy(d => d.Name).ThenBy(d => d.Id)
            .ToListAsync(cancellationToken);
        return assigned.ToLookup(a => a.VehicleId, a => new AssignedDriverResponse(a.Id, a.Name, a.LicenceExpired));
    }

    /// <summary>
    /// The due item that falls due first (specs/vehicles.md, 7.2): the earliest due date; of two on the same day, the
    /// worse status. Only a date can say which falls due first: a distance limit is never compared with a date
    /// (FR-C3a), so an item with no due date is never the next due.
    /// </summary>
    private static NextDueResponse? NextDue(IEnumerable<DueItem> items) =>
        items
            .Where(d => d.DueDate is not null)
            .OrderBy(d => d.DueDate)
            .ThenByDescending(d => Rank(d.Status))
            .ThenBy(d => DisplayOrder(d.ObligationCode))
            .Select(d => new NextDueResponse(Rule(d).ObligationName, ApiCodes.Of(d.Status), d.DueDate, d.DueOdometerKm))
            .FirstOrDefault();

    /// <summary>
    /// The due item whose end reading comes first (Hugo, 2026-12-14). Shown beside the next due date, since neither says
    /// which of the two comes first (FR-C3a).
    /// </summary>
    private static NextDueDistanceResponse? NextDueDistance(IEnumerable<DueItem> items, int? latestKm) =>
        items
            .Where(d => d.DueOdometerKm is not null)
            .OrderBy(d => d.DueOdometerKm)
            .ThenBy(d => DisplayOrder(d.ObligationCode))
            .Select(d => new NextDueDistanceResponse(Rule(d).ObligationName, ApiCodes.Of(d.Status), d.DueOdometerKm!.Value, d.DueOdometerKm - latestKm)) // Not null: filtered above.
            .FirstOrDefault();

    private static DueItemResponse ToResponse(DueItem d)
    {
        var rule = Rule(d);
        return new DueItemResponse(
            d.Id,
            ApiCodes.Of(d.ObligationCode),
            rule.ObligationName,
            ApiCodes.Of(d.Status),
            d.DueDate,
            d.DueOdometerKm,
            d.Reason,
            d.MissingFact,
            new DueItemRuleResponse(rule.Code, d.RuleVersion, rule.SourceUrl, rule.SourceCheckedOn));
    }

    // Every stored code is one of the rules': items are written only from ComplianceRules, and a rule removed later
    // is removed together with a recalculation that replaces its items.
    private static ComplianceRule Rule(DueItem item) =>
        ComplianceRules.Find(item.RuleCode) ?? throw new InvalidOperationException($"Unknown rule {item.RuleCode}.");

    // The vehicle's compliance status as a number, worst highest, as the list query works it out in the database.
    private static int Rank(ComplianceStatus status) => status switch
    {
        ComplianceStatus.Overdue => 3,
        ComplianceStatus.DueSoon => 2,
        ComplianceStatus.Unknown => 1,
        _ => 0,
    };

    private static int Rank(DueItemStatus status) => status switch
    {
        DueItemStatus.Overdue => 3,
        DueItemStatus.DueSoon => 2,
        DueItemStatus.MissingData => 1,
        _ => 0,
    };

    private static ComplianceStatus Status(int rank) => rank switch
    {
        3 => ComplianceStatus.Overdue,
        2 => ComplianceStatus.DueSoon,
        1 => ComplianceStatus.Unknown,
        _ => ComplianceStatus.Ok,
    };

    private static int DisplayOrder(ObligationCode code) => code switch
    {
        ObligationCode.Rego => 0,
        ObligationCode.Wof => 1,
        ObligationCode.Cof => 2,
        _ => 3,
    };

    private static ComplianceRecordResponse ToResponse(
        ComplianceRecord r, PersonResponse? addedBy, DateTimeOffset addedAt, LogEntry? cost, bool canAddCost, IEnumerable<Attachment> files) =>
        new(
            r.Id,
            ApiCodes.Of(r.ObligationCode),
            r.IssuedOn,
            r.ExpiryDate,
            r.EndOdometerKm,
            r.CertificateNumber,
            r.Notes,
            ApiCodes.Of(r.Result),
            r.FailureReason,
            r.PlaceName,
            r.PlaceAddress,
            r.OdometerKm,
            addedBy,
            addedAt,
            cost?.Amount,
            cost?.Currency,
            canAddCost,
            files.Select(f => f.ToResponse()).ToList());

    private static OdometerReadingResponse ToResponse(OdometerReading r, PersonResponse? addedBy) =>
        new(r.Id, r.ReadingKm, ApiCodes.Of(r.Source), r.RecordedAt, addedBy);
}
