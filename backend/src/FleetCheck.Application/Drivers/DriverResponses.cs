using FleetCheck.Application.Common;

namespace FleetCheck.Application.Drivers;

/// <summary>A driver in the list.</summary>
/// <param name="Status"><c>active</c> or <c>archived</c>.</param>
/// <param name="User">The linked user, or null.</param>
/// <param name="CurrentVehicleCount">How many vehicles are assigned to them now.</param>
/// <param name="Licence">Null when the caller may not see it (specs/vehicles.md, "Driver licences and their reminder").</param>
public sealed record DriverResponse(
    Guid Id,
    string Name,
    string Status,
    DriverUserResponse? User,
    int CurrentVehicleCount,
    DriverLicenceResponse? Licence,
    uint RowVersion);

/// <summary>The expiry date of a driver's licence, and what it means today.</summary>
/// <param name="ExpiresOn">Null when not given.</param>
/// <param name="Status"><c>none</c> (no date), <c>ok</c>, <c>renewable</c>, <c>due_soon</c> or <c>overdue</c>.</param>
public sealed record DriverLicenceResponse(DateOnly? ExpiresOn, string Status);

/// <summary>The signed-in user's own licence, as their linked driver.</summary>
/// <param name="ExpiresOn">As in <see cref="DriverLicenceResponse"/>.</param>
/// <param name="Status">As in <see cref="DriverLicenceResponse"/>.</param>
/// <param name="RowVersion">The driver's version; a change sends back the one read, and a stale one gets 409.</param>
public sealed record MyLicenceResponse(DateOnly? ExpiresOn, string Status, uint RowVersion);

/// <summary>One driver with their assignments.</summary>
/// <param name="Licence">As in <see cref="DriverResponse"/>.</param>
/// <param name="Assignments">Current ones first, then the latest start first.</param>
public sealed record DriverDetailResponse(
    Guid Id,
    string Name,
    string Status,
    DriverUserResponse? User,
    int CurrentVehicleCount,
    DriverLicenceResponse? Licence,
    uint RowVersion,
    IReadOnlyList<VehicleAssignmentResponse> Assignments);

/// <summary>The user a driver is linked to.</summary>
public sealed record DriverUserResponse(Guid Id, string DisplayName);

/// <summary>A driver assigned to a vehicle.</summary>
/// <param name="EndDate">Null while current.</param>
/// <param name="AssignedBy">Null when the system did (demo data).</param>
/// <param name="AssignedAt">When it was entered, UTC; later than <paramref name="StartDate"/> when entered afterwards.</param>
/// <param name="EndedBy">Who ended or returned it, or archived its vehicle or driver; null while current, and when the system did.</param>
/// <param name="EndedAt">When that was done, UTC; null while current.</param>
public sealed record VehicleAssignmentResponse(
    Guid Id,
    AssignedVehicleResponse Vehicle,
    AssignedDriverResponse Driver,
    DateOnly StartDate,
    DateOnly? EndDate,
    PersonResponse? AssignedBy,
    DateTimeOffset AssignedAt,
    PersonResponse? EndedBy,
    DateTimeOffset? EndedAt);

public sealed record AssignedVehicleResponse(Guid Id, string Plate);

/// <summary>A driver's name, all that someone who can see the vehicle learns about them (FR-V4).</summary>
/// <param name="LicenceExpired">
/// Their licence has expired, so they must not drive; said only to who may see the licence, and false for anyone else.
/// </param>
public sealed record AssignedDriverResponse(Guid Id, string Name, bool LicenceExpired);
