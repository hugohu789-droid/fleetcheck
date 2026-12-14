using FleetCheck.Application.Common;
using FleetCheck.Application.Dashboard;
using FleetCheck.Application.Vehicles;
using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Drivers;
using FleetCheck.Domain.Vehicles;
using FleetCheck.Infrastructure.Compliance;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace FleetCheck.Infrastructure.Dashboard;

/// <summary>
/// The dashboard's figures (specs/dashboard.md, Demo v1), from the stored due items, which every write and the daily
/// job keep current. Only the vehicles the user may see (<see cref="VisibleVehicles"/>); archived vehicles are left out.
/// </summary>
internal sealed class DashboardQueries(
    FleetCheckDbContext db, VisibleVehicles visible, ICurrentTenant currentTenant, IBusinessDate businessDate) : IDashboard
{
    private const int _next30Days = 30;

    // The order the engine lists obligations in, as on the vehicle page.
    private static readonly ObligationCode[] _obligations = [ObligationCode.Rego, ObligationCode.Wof, ObligationCode.Cof, ObligationCode.Ruc];

    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        var vehicles = visible.Vehicles.AsNoTracking()
            .Where(v => v.OperationalStatus != OperationalStatus.Archived);
        var items = visible.DueItems.AsNoTracking()
            .Where(d => vehicles.Any(v => v.Id == d.VehicleId));

        // A vehicle's status is its worst item (ComplianceEngine.VehicleStatus), worked out in the database as the
        // Vehicles list does; no items is ok.
        var ranks = await vehicles
            .Select(v => new
            {
                Rank = items.Any(d => d.VehicleId == v.Id && d.Status == DueItemStatus.Overdue) ? 3
                    : items.Any(d => d.VehicleId == v.Id && d.Status == DueItemStatus.DueSoon) ? 2
                    : items.Any(d => d.VehicleId == v.Id && d.Status == DueItemStatus.MissingData) ? 1
                    : 0,
                NotRoadLegal = items.Any(d => d.VehicleId == v.Id
                    && d.Status == DueItemStatus.Overdue
                    && (d.ObligationCode == ObligationCode.Rego || d.ObligationCode == ObligationCode.Wof || d.ObligationCode == ObligationCode.Cof)),
            })
            .GroupBy(v => new { v.Rank, v.NotRoadLegal })
            .Select(g => new { g.Key.Rank, g.Key.NotRoadLegal, Count = g.Count() })
            .ToListAsync(cancellationToken);
        int Count(int rank) => ranks.Where(r => r.Rank == rank).Sum(r => r.Count);

        var due = await items
            .Where(d => d.Status == DueItemStatus.DueSoon || d.Status == DueItemStatus.Overdue)
            .GroupBy(d => new { d.ObligationCode, d.Status })
            .Select(g => new { g.Key.ObligationCode, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Only items with a due date: a distance limit has no day to put it on (FR-C3a). Overdue first, then the items
        // due from today to today plus 30; the stored status is used for overdue, the date for the rest.
        var today = await OrganisationDate.TodayAsync(db, currentTenant, businessDate, cancellationToken);
        var last = today.AddDays(_next30Days);
        var upcoming = await items
            .Where(d => d.DueDate != null
                && (d.Status == DueItemStatus.Overdue || (d.DueDate >= today && d.DueDate <= last && d.Status != DueItemStatus.Ok)))
            .Join(vehicles, d => d.VehicleId, v => v.Id, (d, v) => new { d.DueDate, d.VehicleId, v.Plate, d.RuleCode, d.Status, d.ObligationCode })
            .ToListAsync(cancellationToken);

        return new DashboardResponse(
            new ComplianceCountsResponse(Count(0), Count(2), Count(3), Count(1)),
            ranks.Where(r => r.NotRoadLegal).Sum(r => r.Count),
            _obligations.Select(o => new DueByObligationResponse(
                ApiCodes.Of(o),
                ObligationName(o),
                due.Where(d => d.ObligationCode == o && d.Status == DueItemStatus.DueSoon).Sum(d => d.Count),
                due.Where(d => d.ObligationCode == o && d.Status == DueItemStatus.Overdue).Sum(d => d.Count))).ToList(),
            upcoming
                .OrderBy(d => d.Status == DueItemStatus.Overdue ? 0 : 1)
                .ThenBy(d => d.DueDate)
                .ThenBy(d => d.Plate, StringComparer.Ordinal)
                .ThenBy(d => Array.IndexOf(_obligations, d.ObligationCode))
                .Select(d => new UpcomingDueItemResponse(
                    d.DueDate!.Value, d.VehicleId, d.Plate, Rule(d.RuleCode).ObligationName, ApiCodes.Of(d.Status)))
                .ToList(),
            await DriverLicencesAsync(today, cancellationToken));
    }

    private async Task<DriverLicenceCountsResponse?> DriverLicencesAsync(DateOnly today, CancellationToken cancellationToken)
    {
        if (!await visible.SeesAllLicencesAsync(cancellationToken))
        {
            return null;
        }

        var dueSoon = DriverLicence.DueSoonUntil(today);
        var drivers = visible.DriversWithVisibleLicence.Where(d => d.Status == DriverStatus.Active);
        return new DriverLicenceCountsResponse(
            await drivers.CountAsync(d => d.LicenceExpiresOn < today, cancellationToken),
            await drivers.CountAsync(d => d.LicenceExpiresOn >= today && d.LicenceExpiresOn <= dueSoon, cancellationToken));
    }

    // Every jurisdiction's rule for an obligation has the same name ("Registration" for NZ and NSW).
    private static string ObligationName(ObligationCode obligation) =>
        ComplianceRules.All.First(r => r.Obligation == obligation).ObligationName;

    private static ComplianceRule Rule(string code) =>
        ComplianceRules.Find(code) ?? throw new InvalidOperationException($"Unknown rule {code}.");
}
