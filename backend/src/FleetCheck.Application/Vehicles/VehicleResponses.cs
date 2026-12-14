using FleetCheck.Application.Common;
using FleetCheck.Application.Drivers;
using FleetCheck.Application.Files;

namespace FleetCheck.Application.Vehicles;

/// <summary>A vehicle in the list (specs/vehicles.md, Demo v1, part 1).</summary>
/// <param name="OperationalStatus"><c>in_service</c>, <c>off_road</c> or <c>archived</c>.</param>
/// <param name="ComplianceStatus"><c>ok</c>, <c>due_soon</c>, <c>overdue</c> or <c>unknown</c>.</param>
/// <param name="NotRoadLegal">An overdue registration, WoF or CoF (FR-V7).</param>
/// <param name="NextDue">The due item that falls due first, or null.</param>
/// <param name="NextDueDistance">The due item with the lowest end reading, or null: beside the date, never compared with it (FR-C3a).</param>
/// <param name="AssignedDrivers">The drivers assigned now, by name (FR-V4).</param>
/// <param name="AssignedToMe">One of them is the driver linked to the signed-in user.</param>
/// <param name="MainPhotoId">The file of its oldest photo; null with none, and where files are off.</param>
public sealed record VehicleSummaryResponse(
    Guid Id,
    string Plate,
    string Make,
    string Model,
    int Year,
    string JurisdictionCode,
    string OperationalStatus,
    string ComplianceStatus,
    bool NotRoadLegal,
    NextDueResponse? NextDue,
    NextDueDistanceResponse? NextDueDistance,
    IReadOnlyList<AssignedDriverResponse> AssignedDrivers,
    bool AssignedToMe,
    Guid? MainPhotoId);

/// <summary>The due item that falls due first (specs/vehicles.md, 7.2).</summary>
/// <param name="Status"><c>overdue</c>, <c>due_soon</c>, <c>ok</c> or <c>missing_data</c>.</param>
public sealed record NextDueResponse(string ObligationName, string Status, DateOnly? DueDate, int? DueOdometerKm);

/// <summary>The due item whose distance runs out first (specs/vehicles.md, 7.2).</summary>
/// <param name="KmLeft">To the end, from the latest reading; negative when past it, null with no reading.</param>
public sealed record NextDueDistanceResponse(string ObligationName, string Status, int DueOdometerKm, int? KmLeft);

/// <summary>One vehicle with its facts, due items and history (specs/vehicles.md, Demo v1, part 1).</summary>
/// <param name="Use"><c>private</c>, <c>rental</c> or <c>commercial</c>.</param>
/// <param name="FuelType"><c>petrol</c>, <c>diesel</c>, <c>electric</c>, <c>hybrid</c> or <c>other</c>.</param>
/// <param name="Odometer">The latest reading, or null when there is none.</param>
/// <param name="Records">Every compliance record, newest <c>issuedOn</c> first.</param>
/// <param name="OdometerReadings">The latest 20 readings, newest first.</param>
/// <param name="MyAssignmentId">The signed-in user's own assignment of it, which they can return; null when they have none.</param>
/// <param name="NextServiceDate">From the latest service entry, for everyone who sees the vehicle; null when it gave none.</param>
/// <param name="NextServiceKm">As <paramref name="NextServiceDate"/>: a service can give either, or both.</param>
/// <param name="Photos">Of the vehicle itself, oldest first, the first being the main one; empty where files are off.</param>
/// <param name="RowVersion">The row's version; an edit sends back the one it read, and a stale one gets 409.</param>
public sealed record VehicleResponse(
    Guid Id,
    string Plate,
    string Make,
    string Model,
    int Year,
    string JurisdictionCode,
    string OperationalStatus,
    string ComplianceStatus,
    bool NotRoadLegal,
    NextDueResponse? NextDue,
    IReadOnlyList<AssignedDriverResponse> AssignedDrivers,
    bool AssignedToMe,
    string? Vin,
    string Use,
    int GvmKg,
    string FuelType,
    DateOnly? FirstRegisteredNz,
    DateOnly? FirstRegisteredAnywhere,
    OdometerReadingResponse? Odometer,
    IReadOnlyList<DueItemResponse> DueItems,
    IReadOnlyList<ComplianceRecordResponse> Records,
    IReadOnlyList<OdometerReadingResponse> OdometerReadings,
    Guid? MyAssignmentId,
    DateOnly? NextServiceDate,
    int? NextServiceKm,
    IReadOnlyList<FileResponse> Photos,
    uint RowVersion);

/// <summary>
/// A due item (specs/vehicles.md, 7.2; specs/compliance-engine.md, Demo v1). Calculated from task 3 of Demo v1;
/// until then a vehicle has none.
/// </summary>
/// <param name="ObligationCode"><c>wof</c>, <c>cof</c>, <c>rego</c> or <c>ruc</c>.</param>
/// <param name="Status"><c>overdue</c>, <c>due_soon</c>, <c>ok</c> or <c>missing_data</c>.</param>
/// <param name="Reason">One plain-language sentence saying why.</param>
/// <param name="MissingFact">The fact to enter, for <c>missing_data</c>; otherwise null.</param>
public sealed record DueItemResponse(
    Guid Id,
    string ObligationCode,
    string ObligationName,
    string Status,
    DateOnly? DueDate,
    int? DueOdometerKm,
    string Reason,
    string? MissingFact,
    DueItemRuleResponse Rule);

/// <summary>The rule a due item comes from, with its cited source (CLAUDE.md, Compliance engine).</summary>
public sealed record DueItemRuleResponse(string Code, int Version, string SourceUrl, DateOnly SourceCheckedOn);

/// <summary>A compliance record as issued (FR-C4a: its expiry is never recalculated).</summary>
/// <param name="ObligationCode"><c>wof</c>, <c>cof</c>, <c>rego</c> or <c>ruc</c>.</param>
/// <param name="ExpiryDate">The printed expiry; null for RUC.</param>
/// <param name="EndOdometerKm">The RUC licence's end reading; null for the others.</param>
/// <param name="Result"><c>passed</c> or <c>failed</c>; only a WoF or CoF can be failed, and then has no expiry.</param>
/// <param name="PlaceName">Who did the inspection.</param>
/// <param name="OdometerKm">The reading on the paper.</param>
/// <param name="AddedBy">Null when the system added it (demo data, an import).</param>
/// <param name="AddedAt">When it was entered, UTC.</param>
/// <param name="Amount">What it cost, from its log entry; null when there is none or the caller may not see that entry.</param>
/// <param name="Currency">With an amount.</param>
/// <param name="CanAddCost">It has no cost, not even one the caller may not see, and the caller may add it.</param>
/// <param name="Files">Its photos, oldest first; everyone who sees the vehicle sees them.</param>
public sealed record ComplianceRecordResponse(
    Guid Id,
    string ObligationCode,
    DateOnly IssuedOn,
    DateOnly? ExpiryDate,
    int? EndOdometerKm,
    string? CertificateNumber,
    string? Notes,
    string Result,
    string? FailureReason,
    string? PlaceName,
    string? PlaceAddress,
    int? OdometerKm,
    PersonResponse? AddedBy,
    DateTimeOffset AddedAt,
    decimal? Amount,
    string? Currency,
    bool CanAddCost,
    IReadOnlyList<FileResponse> Files);

/// <summary>An odometer reading.</summary>
/// <param name="Source"><c>manual</c> or <c>import</c>.</param>
/// <param name="RecordedAt">When the server took it, UTC.</param>
/// <param name="AddedBy">Null when the system added it.</param>
public sealed record OdometerReadingResponse(Guid Id, int ReadingKm, string Source, DateTimeOffset RecordedAt, PersonResponse? AddedBy);
