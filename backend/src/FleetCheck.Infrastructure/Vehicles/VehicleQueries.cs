using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Vehicles;

/// <summary>
/// Every query here runs through the tenant filter (SPEC 7.1 rule 2): <c>vehicle</c>, <c>compliance_record</c> and
/// <c>odometer_reading</c> are tenant-owned, so another organisation's vehicles are neither listed, counted nor found.
/// </summary>
/// <remarks>
/// Due items are calculated from task 3 of Demo v1 (specs/vehicles.md, part 1). Until then every vehicle is
/// <c>unknown</c>, road legal as far as the server knows, with no next due item; the compliance filters and sorts
/// work on those values: <c>complianceStatus=unknown</c> keeps every vehicle, any other status and
/// <c>notRoadLegal=true</c> keep none, and both sorts leave the plate order.
/// </remarks>
internal sealed class VehicleQueries(FleetCheckDbContext db) : IVehicles
{
    // The latest readings shown on the vehicle page (specs/vehicles.md, Demo v1, part 1).
    private const int _readingsShown = 20;

    private static readonly string _unknown = ApiCodes.Of(ComplianceStatus.Unknown);

    public async Task<(IReadOnlyList<VehicleSummaryResponse> Items, int Total)> ListAsync(ListVehiclesRequest request, CancellationToken cancellationToken)
    {
        var query = db.Set<Vehicle>().AsNoTracking();

        // Archived vehicles are left out unless asked for.
        var status = ApiCodes.Parse<OperationalStatus>(request.OperationalStatus);
        query = status is { } wanted
            ? query.Where(v => v.OperationalStatus == wanted)
            : query.Where(v => v.OperationalStatus != OperationalStatus.Archived);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{EscapeLike(request.Search.Trim())}%";
            query = query.Where(v =>
                EF.Functions.ILike(v.Plate, pattern, "\\")
                || EF.Functions.ILike(v.Make, pattern, "\\")
                || EF.Functions.ILike(v.Model, pattern, "\\"));
        }

        if ((request.ComplianceStatus is not null && request.ComplianceStatus != _unknown) || request.NotRoadLegal == true)
        {
            query = query.Where(_ => false);
        }

        // Plate is unique in the organisation, so the order is total and pages neither overlap nor skip a vehicle.
        // Until task 3, nextDueDate and complianceStatus are the same for every vehicle, so the plate order decides;
        // a descending sort of those reverses nothing.
        query = request.Sort == "-plate" ? query.OrderByDescending(v => v.Plate) : query.OrderBy(v => v.Plate);

        // The count and the page are two queries with no transaction between them, as for users: a vehicle added in
        // between can make the total one off for that answer.
        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .Skip((request.Page - 1) * request.PageSize) // The validator keeps this within an int.
            .Take(request.PageSize)
            .Select(v => new { v.Id, v.Plate, v.Make, v.Model, v.Year, v.JurisdictionCode, v.OperationalStatus })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(v => new VehicleSummaryResponse(
                v.Id, v.Plate, v.Make, v.Model, v.Year, v.JurisdictionCode, ApiCodes.Of(v.OperationalStatus), _unknown, false, null))
            .ToList();
        return (items, total);
    }

    public async Task<VehicleResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var vehicle = await db.Set<Vehicle>()
            .AsNoTracking()
            .Where(v => v.Id == id)
            .Select(v => new { Vehicle = v, RowVersion = EF.Property<uint>(v, AuditColumns.RowVersion) })
            .SingleOrDefaultAsync(cancellationToken);
        if (vehicle is null)
        {
            return null;
        }

        // Newest issue date first; records issued the same day, newest entered first (UUID v7 keys are time-ordered).
        var records = await db.Set<ComplianceRecord>()
            .AsNoTracking()
            .Where(r => r.VehicleId == id)
            .OrderByDescending(r => r.IssuedOn)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);
        var readings = await db.Set<OdometerReading>()
            .AsNoTracking()
            .Where(r => r.VehicleId == id)
            .OrderByDescending(r => r.RecordedAt)
            .ThenByDescending(r => r.Id)
            .Take(_readingsShown)
            .ToListAsync(cancellationToken);

        var v = vehicle.Vehicle;
        var readingResponses = readings.Select(ToResponse).ToList();
        return new VehicleResponse(
            v.Id,
            v.Plate,
            v.Make,
            v.Model,
            v.Year,
            v.JurisdictionCode,
            ApiCodes.Of(v.OperationalStatus),
            _unknown,
            NotRoadLegal: false,
            NextDue: null,
            v.Vin,
            ApiCodes.Of(v.Use),
            v.GvmKg,
            ApiCodes.Of(v.FuelType),
            v.FirstRegisteredNz,
            v.FirstRegisteredAnywhere,
            readingResponses.FirstOrDefault(),
            DueItems: [],
            records.Select(r => new ComplianceRecordResponse(
                r.Id, ApiCodes.Of(r.ObligationCode), r.IssuedOn, r.ExpiryDate, r.EndOdometerKm, r.CertificateNumber, r.Notes)).ToList(),
            readingResponses,
            vehicle.RowVersion);
    }

    private static OdometerReadingResponse ToResponse(OdometerReading r) =>
        new(r.Id, r.ReadingKm, ApiCodes.Of(r.Source), r.RecordedAt);

    // The search text is matched as typed: % and _ (and the escape character itself) are not wildcards.
    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
