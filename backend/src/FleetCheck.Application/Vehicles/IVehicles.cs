namespace FleetCheck.Application.Vehicles;

/// <summary>
/// The vehicles of the current organisation, read through the tenant filter (SPEC 7.1 rule 2). Implemented in
/// Infrastructure.
/// </summary>
public interface IVehicles
{
    /// <summary>One page of the organisation's vehicles matching the request, and how many match in all.</summary>
    Task<(IReadOnlyList<VehicleSummaryResponse> Items, int Total)> ListAsync(ListVehiclesRequest request, CancellationToken cancellationToken);

    /// <summary>The current organisation's vehicle with <paramref name="id"/>; null when it has none.</summary>
    Task<VehicleResponse?> FindAsync(Guid id, CancellationToken cancellationToken);
}
