using System.Linq.Expressions;
using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Users;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Drivers;

/// <summary>
/// Every query here runs through the tenant filter (SPEC 7.1 rule 2): drivers, assignments, vehicles and users are all
/// tenant-owned, so nothing of another organisation is listed, counted or found. Assignments, and a driver's number of
/// vehicles, cover only the vehicles the user may see (<see cref="VisibleVehicles"/>).
/// </summary>
internal sealed class DriverQueries(
    FleetCheckDbContext db, VisibleVehicles visible, ICurrentTenant currentTenant, IBusinessDate businessDate) : IDrivers
{
    public async Task<(IReadOnlyList<DriverResponse> Items, int Total)> ListAsync(ListDriversRequest request, CancellationToken cancellationToken)
    {
        var status = ApiCodes.Parse<DriverStatus>(request.Status)!.Value; // Checked by the validator.
        var drivers = db.Set<Driver>().AsNoTracking().Where(d => d.Status == status);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = LikePattern.Containing(request.Search);
            drivers = drivers.Where(d => EF.Functions.ILike(d.Name, pattern, LikePattern.Escape));
        }

        var today = await TodayAsync(cancellationToken);
        var seen = visible.DriversWithVisibleLicence;
        if (ApiCodes.Parse<LicenceStatus>(request.LicenceStatus) is { } licence)
        {
            drivers = drivers.Where(d => seen.Any(s => s.Id == d.Id)).Where(HasLicence(licence, today));
        }

        var total = await drivers.CountAsync(cancellationToken);

        // Names are not unique, so the ID ends the order: pages neither overlap nor skip a driver.
        // By licence, a date the user may not see sorts as none: the order must not tell it. No date comes last either way.
        Expression<Func<Driver, DateOnly?>> date = d => seen.Any(s => s.Id == d.Id) ? d.LicenceExpiresOn : null;
        var ordered = request.Sort switch
        {
            "-name" => drivers.OrderByDescending(d => d.Name),
            "licenceExpiresOn" => drivers.OrderBy(d => !seen.Any(s => s.Id == d.Id && s.LicenceExpiresOn != null)).ThenBy(date).ThenBy(d => d.Name),
            "-licenceExpiresOn" => drivers.OrderBy(d => !seen.Any(s => s.Id == d.Id && s.LicenceExpiresOn != null)).ThenByDescending(date).ThenBy(d => d.Name),
            _ => drivers.OrderBy(d => d.Name),
        };
        var rows = await ordered.ThenBy(d => d.Id)
            .Skip((request.Page - 1) * request.PageSize) // The validator keeps this within an int.
            .Take(request.PageSize)
            .Select(Project())
            .ToListAsync(cancellationToken);
        return (rows.Select(r => new DriverResponse(
            r.Id, r.Name, ApiCodes.Of(r.Status), r.User, r.CurrentVehicleCount, Licence(r, today), r.RowVersion)).ToList(), total);
    }

    public async Task<MyLicenceResponse?> MyLicenceAsync(CancellationToken cancellationToken)
    {
        var mine = await visible.MyDriver.AsNoTracking()
            .Select(d => new { d.LicenceExpiresOn, RowVersion = EF.Property<uint>(d, AuditColumns.RowVersion) })
            .SingleOrDefaultAsync(cancellationToken);
        return mine is null
            ? null
            : new MyLicenceResponse(
                mine.LicenceExpiresOn,
                ApiCodes.Of(DriverLicence.StatusOf(mine.LicenceExpiresOn, await TodayAsync(cancellationToken))),
                mine.RowVersion);
    }

    public async Task<DriverDetailResponse?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Set<Driver>().AsNoTracking().Where(d => d.Id == id).Select(Project()).SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var assignments = await AssignmentsAsync(a => a.DriverId == id, cancellationToken);
        return new DriverDetailResponse(row.Id, row.Name, ApiCodes.Of(row.Status), row.User, row.CurrentVehicleCount, Licence(row, await TodayAsync(cancellationToken)), row.RowVersion, assignments);
    }

    public async Task<IReadOnlyList<VehicleAssignmentResponse>?> ForVehicleAsync(Guid vehicleId, CancellationToken cancellationToken) =>
        await visible.Vehicles.AnyAsync(v => v.Id == vehicleId, cancellationToken)
            ? await AssignmentsAsync(a => a.VehicleId == vehicleId, cancellationToken)
            : null;

    public async Task<VehicleAssignmentResponse?> FindAssignmentAsync(Guid id, CancellationToken cancellationToken) =>
        (await AssignmentsAsync(a => a.Id == id, cancellationToken)).SingleOrDefault();

    // Current ones first, then the latest start; two from the same day, the one entered last first (UUID v7 keys).
    private async Task<List<VehicleAssignmentResponse>> AssignmentsAsync(
        Expression<Func<VehicleAssignment, bool>> which, CancellationToken cancellationToken)
    {
        var users = db.Set<AppUser>();
        var licences = visible.DriversWithVisibleLicence;
        var today = await TodayAsync(cancellationToken);
        return await visible.Assignments.AsNoTracking().Where(which)
            .Join(visible.Vehicles, a => a.VehicleId, v => v.Id, (a, v) => new { Assignment = a, v.Plate })
            .Join(db.Set<Driver>(), x => x.Assignment.DriverId, d => d.Id, (x, d) => new { x.Assignment, x.Plate, d.Name })
            .OrderBy(x => x.Assignment.EndDate != null)
            .ThenByDescending(x => x.Assignment.StartDate)
            .ThenByDescending(x => x.Assignment.Id)
            .Select(x => new VehicleAssignmentResponse(
                x.Assignment.Id,
                new AssignedVehicleResponse(x.Assignment.VehicleId, x.Plate),
                new AssignedDriverResponse(
                    x.Assignment.DriverId, x.Name, licences.Any(d => d.Id == x.Assignment.DriverId && d.LicenceExpiresOn < today)),
                x.Assignment.StartDate,
                x.Assignment.EndDate,
                users.Where(u => u.Id == EF.Property<Guid?>(x.Assignment, AuditColumns.CreatedBy))
                    .Select(u => new PersonResponse(u.Id, u.DisplayName)).SingleOrDefault(),
                EF.Property<DateTimeOffset>(x.Assignment, AuditColumns.CreatedAt),
                // Ending is the only change ever made to an assignment, so whoever changed it last ended it, then.
                users.Where(u => x.Assignment.EndDate != null && u.Id == EF.Property<Guid?>(x.Assignment, AuditColumns.UpdatedBy))
                    .Select(u => new PersonResponse(u.Id, u.DisplayName)).SingleOrDefault(),
                x.Assignment.EndDate != null ? EF.Property<DateTimeOffset>(x.Assignment, AuditColumns.UpdatedAt) : null))
            .ToListAsync(cancellationToken);
    }

    private Expression<Func<Driver, Row>> Project()
    {
        var assignments = visible.Assignments;
        var licences = visible.DriversWithVisibleLicence;
        return d => new Row(
            d.Id,
            d.Name,
            d.Status,
            db.Set<AppUser>().Where(u => u.Id == d.UserId).Select(u => new DriverUserResponse(u.Id, u.DisplayName)).SingleOrDefault(),
            assignments.Count(a => a.DriverId == d.Id && a.EndDate == null),
            licences.Any(l => l.Id == d.Id),
            d.LicenceExpiresOn,
            EF.Property<uint>(d, AuditColumns.RowVersion));
    }

    // The status as limits on the date, so the database filters; StatusOf says the same of one date.
    private static Expression<Func<Driver, bool>> HasLicence(LicenceStatus status, DateOnly today)
    {
        var dueSoon = DriverLicence.DueSoonUntil(today);
        var renewable = DriverLicence.RenewableUntil(today);
        return status switch
        {
            LicenceStatus.None => d => d.LicenceExpiresOn == null,
            LicenceStatus.Overdue => d => d.LicenceExpiresOn < today,
            LicenceStatus.DueSoon => d => d.LicenceExpiresOn >= today && d.LicenceExpiresOn <= dueSoon,
            LicenceStatus.Renewable => d => d.LicenceExpiresOn > dueSoon && d.LicenceExpiresOn <= renewable,
            _ => d => d.LicenceExpiresOn > renewable,
        };
    }

    private static DriverLicenceResponse? Licence(Row row, DateOnly today) =>
        row.SeesLicence ? new(row.LicenceExpiresOn, ApiCodes.Of(DriverLicence.StatusOf(row.LicenceExpiresOn, today))) : null;

    private Task<DateOnly> TodayAsync(CancellationToken cancellationToken) =>
        OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);

    private sealed record Row(
        Guid Id,
        string Name,
        DriverStatus Status,
        DriverUserResponse? User,
        int CurrentVehicleCount,
        bool SeesLicence,
        DateOnly? LicenceExpiresOn,
        uint RowVersion);
}
