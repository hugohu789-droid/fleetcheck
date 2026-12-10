using FleetCheck.Application.Common;

namespace FleetCheck.Application.Vehicles;

/// <summary>Use case for <c>GET /api/vehicles/{id}</c>: one vehicle of the organisation with its history.</summary>
public sealed class GetVehicle(IVehicles vehicles)
{
    /// <exception cref="NotFoundException">
    /// No such vehicle in the current organisation, whether the ID is made up or another organisation's (SPEC 7.1 rule 7).
    /// </exception>
    public async Task<VehicleResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken) =>
        await vehicles.FindAsync(id, cancellationToken) ?? throw new NotFoundException("Vehicle", id);
}
