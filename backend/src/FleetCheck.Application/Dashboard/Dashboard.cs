using FleetCheck.Application.Common;

namespace FleetCheck.Application.Dashboard;

/// <summary>
/// <c>GET /api/dashboard</c> (specs/dashboard.md, Demo v1): the organisation's compliance at a glance. Archived vehicles
/// are left out of every count and list.
/// </summary>
/// <param name="DueByObligation">One row per obligation, in display order (registration, WoF, CoF, RUC).</param>
/// <param name="Next30Days">Overdue items first, then items due from today to today plus 30, each by date.</param>
/// <param name="DriverLicences">Null when the caller may not see every driver's licence (specs/vehicles.md).</param>
public sealed record DashboardResponse(
    ComplianceCountsResponse ComplianceCounts,
    int NotRoadLegalCount,
    IReadOnlyList<DueByObligationResponse> DueByObligation,
    IReadOnlyList<UpcomingDueItemResponse> Next30Days,
    DriverLicenceCountsResponse? DriverLicences);

/// <summary>Active drivers whose licence has expired, and whose expires within 60 days.</summary>
public sealed record DriverLicenceCountsResponse(int Overdue, int DueSoon);

/// <summary>Vehicles by compliance status (the worst of their due items).</summary>
public sealed record ComplianceCountsResponse(int Ok, int DueSoon, int Overdue, int Unknown);

/// <summary>How many due items of one obligation are due soon and overdue.</summary>
/// <param name="ObligationCode"><c>rego</c>, <c>wof</c>, <c>cof</c> or <c>ruc</c>.</param>
public sealed record DueByObligationResponse(string ObligationCode, string ObligationName, int DueSoon, int Overdue);

/// <summary>A due item with a due date, on the next-30-days list.</summary>
/// <param name="Status"><c>overdue</c> or <c>due_soon</c>.</param>
public sealed record UpcomingDueItemResponse(DateOnly Date, Guid VehicleId, string Plate, string ObligationName, string Status);

/// <summary>The dashboard's figures for the vehicles the caller may see (specs/roles-and-permissions.md, 3.6). Implemented in Infrastructure.</summary>
public interface IDashboard
{
    Task<DashboardResponse> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Use case for <c>GET /api/dashboard</c>.</summary>
public sealed class GetDashboard(IDashboard dashboard, ICurrentUser user)
{
    public Task<DashboardResponse> ExecuteAsync(CancellationToken cancellationToken)
    {
        user.EnsureOrganisationUser();
        return dashboard.GetAsync(cancellationToken);
    }
}
