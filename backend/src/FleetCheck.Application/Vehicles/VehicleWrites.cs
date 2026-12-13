namespace FleetCheck.Application.Vehicles;

// The write use cases of specs/vehicles.md, Demo v1, part 2. Each makes one change through IVehicleUpdates and
// answers the vehicle as GET /api/vehicles/{id} would now, so the page shows the change without reading it again.

/// <summary>Use case for <c>POST /api/vehicles</c>.</summary>
public sealed class CreateVehicle(IVehicleUpdates updates, GetVehicle getVehicle)
{
    public async Task<VehicleResponse> ExecuteAsync(CreateVehicleRequest request, CancellationToken cancellationToken)
    {
        var id = await updates.CreateAsync(request, cancellationToken);
        return await getVehicle.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>PUT /api/vehicles/{id}</c>.</summary>
public sealed class UpdateVehicle(IVehicleUpdates updates, GetVehicle getVehicle)
{
    public async Task<VehicleResponse> ExecuteAsync(Guid id, UpdateVehicleRequest request, CancellationToken cancellationToken)
    {
        await updates.UpdateAsync(id, request, cancellationToken);
        return await getVehicle.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/vehicles/{id}/status</c> (FR-V9).</summary>
public sealed class ChangeVehicleStatus(IVehicleUpdates updates, GetVehicle getVehicle)
{
    public async Task<VehicleResponse> ExecuteAsync(Guid id, ChangeVehicleStatusRequest request, CancellationToken cancellationToken)
    {
        await updates.ChangeStatusAsync(id, request, cancellationToken);
        return await getVehicle.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/vehicles/{id}/records</c> (FR-V2).</summary>
public sealed class AddComplianceRecord(IVehicleUpdates updates, GetVehicle getVehicle)
{
    public async Task<VehicleResponse> ExecuteAsync(Guid id, AddComplianceRecordRequest request, CancellationToken cancellationToken)
    {
        await updates.AddRecordAsync(id, request, cancellationToken);
        return await getVehicle.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/vehicles/{id}/records/{recordId}/cost</c> (specs/maintenance-and-usage.md, "Vehicle log").</summary>
public sealed class AddRecordCost(IVehicleUpdates updates, GetVehicle getVehicle)
{
    public async Task<VehicleResponse> ExecuteAsync(Guid id, Guid recordId, AddRecordCostRequest request, CancellationToken cancellationToken)
    {
        await updates.AddRecordCostAsync(id, recordId, request, cancellationToken);
        return await getVehicle.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/vehicles/{id}/odometer-readings</c> (FR-V3, FR-V3a).</summary>
public sealed class AddOdometerReading(IVehicleUpdates updates, GetVehicle getVehicle)
{
    public async Task<VehicleResponse> ExecuteAsync(Guid id, AddOdometerReadingRequest request, CancellationToken cancellationToken)
    {
        await updates.AddReadingAsync(id, request, cancellationToken);
        return await getVehicle.ExecuteAsync(id, cancellationToken);
    }
}
