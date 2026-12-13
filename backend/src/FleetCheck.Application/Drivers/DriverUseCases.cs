using FleetCheck.Application.Common;

namespace FleetCheck.Application.Drivers;

// The use cases of specs/vehicles.md, "Drivers and assignments". Each write answers the record as a read would now.

/// <summary>Use case for <c>GET /api/drivers</c>.</summary>
public sealed class ListDrivers(IDrivers drivers)
{
    public async Task<PagedResponse<DriverResponse>> ExecuteAsync(ListDriversRequest request, CancellationToken cancellationToken)
    {
        var (items, total) = await drivers.ListAsync(request, cancellationToken);
        return new PagedResponse<DriverResponse>(items, total, request.Page, request.PageSize);
    }
}

/// <summary>Use case for <c>GET /api/drivers/{id}</c>.</summary>
public sealed class GetDriver(IDrivers drivers)
{
    /// <exception cref="NotFoundException">No such driver in the current organisation (SPEC 7.1 rule 7).</exception>
    public async Task<DriverDetailResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken) =>
        await drivers.FindAsync(id, cancellationToken) ?? throw new NotFoundException("Driver", id);
}

/// <summary>Use case for <c>POST /api/drivers</c>.</summary>
public sealed class CreateDriver(IDriverUpdates updates, GetDriver getDriver)
{
    public async Task<DriverDetailResponse> ExecuteAsync(CreateDriverRequest request, CancellationToken cancellationToken)
    {
        var id = await updates.CreateAsync(request.Name!, cancellationToken); // Required by the validator.
        return await getDriver.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>PUT /api/drivers/{id}</c>.</summary>
public sealed class UpdateDriver(IDriverUpdates updates, GetDriver getDriver)
{
    public async Task<DriverDetailResponse> ExecuteAsync(Guid id, UpdateDriverRequest request, CancellationToken cancellationToken)
    {
        await updates.RenameAsync(id, request.Name!, request.RowVersion!.Value, cancellationToken); // Required by the validator.
        return await getDriver.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/drivers/{id}/archive</c>.</summary>
public sealed class ArchiveDriver(IDriverUpdates updates, GetDriver getDriver)
{
    public async Task<DriverDetailResponse> ExecuteAsync(Guid id, DriverVersionRequest request, CancellationToken cancellationToken)
    {
        await updates.ArchiveAsync(id, request.RowVersion!.Value, cancellationToken); // Required by the validator.
        return await getDriver.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>POST /api/drivers/{id}/restore</c>.</summary>
public sealed class RestoreDriver(IDriverUpdates updates, GetDriver getDriver)
{
    public async Task<DriverDetailResponse> ExecuteAsync(Guid id, DriverVersionRequest request, CancellationToken cancellationToken)
    {
        await updates.RestoreAsync(id, request.RowVersion!.Value, cancellationToken); // Required by the validator.
        return await getDriver.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>PUT /api/drivers/{id}/user</c>.</summary>
public sealed class LinkDriver(IDriverUpdates updates, GetDriver getDriver)
{
    public async Task<DriverDetailResponse> ExecuteAsync(Guid id, LinkDriverRequest request, CancellationToken cancellationToken)
    {
        await updates.LinkAsync(id, request.UserId, request.RowVersion!.Value, cancellationToken); // Required by the validator.
        return await getDriver.ExecuteAsync(id, cancellationToken);
    }
}

/// <summary>Use case for <c>GET /api/vehicles/{id}/assignments</c>.</summary>
public sealed class ListVehicleAssignments(IDrivers drivers)
{
    /// <exception cref="NotFoundException">No such vehicle in the current organisation.</exception>
    public async Task<IReadOnlyList<VehicleAssignmentResponse>> ExecuteAsync(Guid vehicleId, CancellationToken cancellationToken) =>
        await drivers.ForVehicleAsync(vehicleId, cancellationToken) ?? throw new NotFoundException("Vehicle", vehicleId);
}

/// <summary>Use case for <c>POST /api/vehicle-assignments</c>.</summary>
public sealed class AssignVehicle(IDriverUpdates updates, IDrivers drivers)
{
    public async Task<VehicleAssignmentResponse> ExecuteAsync(AssignVehicleRequest request, CancellationToken cancellationToken)
    {
        var id = await updates.AssignAsync(
            request.VehicleId!.Value, request.DriverId!.Value, request.StartDate, cancellationToken); // Required by the validator.
        return await drivers.FindAssignmentAsync(id, cancellationToken) ?? throw new NotFoundException("Assignment", id);
    }
}

/// <summary>Use case for <c>POST /api/vehicle-assignments/{id}/end</c>.</summary>
public sealed class EndAssignment(IDriverUpdates updates, IDrivers drivers)
{
    public async Task<VehicleAssignmentResponse> ExecuteAsync(Guid id, EndAssignmentRequest request, CancellationToken cancellationToken)
    {
        await updates.EndAsync(id, request.EndDate, cancellationToken);
        return await drivers.FindAssignmentAsync(id, cancellationToken) ?? throw new NotFoundException("Assignment", id);
    }
}

/// <summary>Use case for <c>POST /api/vehicle-assignments/{id}/return</c>.</summary>
public sealed class ReturnVehicle(IDriverUpdates updates)
{
    public Task ExecuteAsync(Guid id, ReturnVehicleRequest request, CancellationToken cancellationToken) =>
        updates.ReturnAsync(id, request.ReadingKm, cancellationToken);
}
