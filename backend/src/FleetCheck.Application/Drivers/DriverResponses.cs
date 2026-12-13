namespace FleetCheck.Application.Drivers;

/// <summary>A driver in the list.</summary>
/// <param name="Status"><c>active</c> or <c>archived</c>.</param>
/// <param name="User">The linked user, or null.</param>
/// <param name="CurrentVehicleCount">How many vehicles are assigned to them now.</param>
public sealed record DriverResponse(Guid Id, string Name, string Status, DriverUserResponse? User, int CurrentVehicleCount, uint RowVersion);

/// <summary>One driver with their assignments.</summary>
/// <param name="Assignments">Current ones first, then the latest start first.</param>
public sealed record DriverDetailResponse(
    Guid Id,
    string Name,
    string Status,
    DriverUserResponse? User,
    int CurrentVehicleCount,
    uint RowVersion,
    IReadOnlyList<VehicleAssignmentResponse> Assignments);

/// <summary>The user a driver is linked to.</summary>
public sealed record DriverUserResponse(Guid Id, string DisplayName);

/// <summary>A driver assigned to a vehicle.</summary>
/// <param name="EndDate">Null while current.</param>
public sealed record VehicleAssignmentResponse(
    Guid Id, AssignedVehicleResponse Vehicle, AssignedDriverResponse Driver, DateOnly StartDate, DateOnly? EndDate);

public sealed record AssignedVehicleResponse(Guid Id, string Plate);

/// <summary>A driver's name, all that someone who can see the vehicle learns about them (FR-V4).</summary>
public sealed record AssignedDriverResponse(Guid Id, string Name);
