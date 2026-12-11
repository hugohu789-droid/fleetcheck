using FleetCheck.Application.Common;

namespace FleetCheck.Application.Vehicles;

/// <summary>Use case for <c>GET /api/vehicles</c>: one page of the organisation's vehicles (FR-V0, FR-V1).</summary>
public sealed class ListVehicles(IVehicles vehicles)
{
    public async Task<PagedResponse<VehicleSummaryResponse>> ExecuteAsync(ListVehiclesRequest request, CancellationToken cancellationToken)
    {
        var (items, total) = await vehicles.ListAsync(request, cancellationToken);
        return new PagedResponse<VehicleSummaryResponse>(items, total, request.Page, request.PageSize);
    }
}
