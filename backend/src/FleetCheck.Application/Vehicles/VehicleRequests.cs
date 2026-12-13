namespace FleetCheck.Application.Vehicles;

/// <summary>
/// The vehicle's facts, as <c>POST /api/vehicles</c> and <c>PUT /api/vehicles/{id}</c> both take them, checked by
/// <see cref="VehicleFieldsValidator"/> (specs/vehicles.md, Demo v1, Data). Every property is nullable so a missing
/// field is refused by the validator, naming it, rather than read as a default.
/// </summary>
public interface IVehicleFields
{
    /// <summary>1 to 10 characters, trimmed; stored upper case, unique in the organisation without case.</summary>
    string? Plate { get; }

    /// <summary>17 characters, or blank or null for none.</summary>
    string? Vin { get; }

    string? Make { get; }

    string? Model { get; }

    /// <summary>1900 to next year.</summary>
    int? Year { get; }

    /// <summary><c>NZ</c> or <c>AU-NSW</c>.</summary>
    string? JurisdictionCode { get; }

    /// <summary><c>private</c>, <c>rental</c> or <c>commercial</c>.</summary>
    string? Use { get; }

    /// <summary>1 to 100,000.</summary>
    int? GvmKg { get; }

    /// <summary><c>petrol</c>, <c>diesel</c>, <c>electric</c>, <c>hybrid</c> or <c>other</c>.</summary>
    string? FuelType { get; }

    DateOnly? FirstRegisteredNz { get; }

    DateOnly? FirstRegisteredAnywhere { get; }
}

/// <summary>The body of <c>POST /api/vehicles</c>: the facts, and the operational status it starts with.</summary>
/// <param name="OperationalStatus"><c>in_service</c> or <c>off_road</c>.</param>
public sealed record CreateVehicleRequest(
    string? Plate,
    string? Vin,
    string? Make,
    string? Model,
    int? Year,
    string? JurisdictionCode,
    string? Use,
    int? GvmKg,
    string? FuelType,
    DateOnly? FirstRegisteredNz,
    DateOnly? FirstRegisteredAnywhere,
    string? OperationalStatus) : IVehicleFields;

/// <summary>The body of <c>PUT /api/vehicles/{id}</c>: the facts, and the row version the caller read.</summary>
/// <param name="RowVersion">From <see cref="VehicleResponse.RowVersion"/>; required.</param>
public sealed record UpdateVehicleRequest(
    string? Plate,
    string? Vin,
    string? Make,
    string? Model,
    int? Year,
    string? JurisdictionCode,
    string? Use,
    int? GvmKg,
    string? FuelType,
    DateOnly? FirstRegisteredNz,
    DateOnly? FirstRegisteredAnywhere,
    uint? RowVersion) : IVehicleFields;

/// <summary>The body of <c>POST /api/vehicles/{id}/status</c>.</summary>
/// <param name="OperationalStatus"><c>in_service</c>, <c>off_road</c> or <c>archived</c>.</param>
/// <param name="RowVersion">From <see cref="VehicleResponse.RowVersion"/>; required.</param>
public sealed record ChangeVehicleStatusRequest(string? OperationalStatus, uint? RowVersion);

/// <summary>The body of <c>POST /api/vehicles/{id}/records</c> (FR-V2).</summary>
/// <param name="ObligationCode"><c>wof</c>, <c>cof</c>, <c>rego</c> or <c>ruc</c>.</param>
/// <param name="ExpiryDate">Required for <c>wof</c>, <c>cof</c> and <c>rego</c>, on or after the issue date; none for <c>ruc</c> or a failed inspection.</param>
/// <param name="EndOdometerKm">Required for <c>ruc</c> only: the reading the licence runs to.</param>
/// <param name="CertificateNumber">At most 50 characters, trimmed; blank is none.</param>
/// <param name="Notes">At most 1000 characters, trimmed; blank is none.</param>
/// <param name="Result"><c>passed</c> (when left out) or <c>failed</c>, for <c>wof</c> and <c>cof</c> only.</param>
/// <param name="FailureReason">Required for a failed inspection, at most 1000 characters; none for a passed one.</param>
/// <param name="PlaceName">Who did the inspection, at most 100 characters.</param>
/// <param name="PlaceAddress">At most 200 characters.</param>
/// <param name="OdometerKm">
/// The reading on the paper, 0 to 2,000,000. On a record issued today it is also added as a reading, so it may not be
/// lower than the vehicle's latest (FR-V3a).
/// </param>
/// <param name="Amount">What it cost, GST included; makes a log entry of the record, and needs <c>cost:write</c>.</param>
/// <param name="GstAmount">As printed on the receipt, at most the amount.</param>
/// <param name="PaymentMethod">With an amount: <c>company</c> (when left out) or <c>personal</c>.</param>
public sealed record AddComplianceRecordRequest(
    string? ObligationCode,
    DateOnly? IssuedOn,
    DateOnly? ExpiryDate,
    int? EndOdometerKm,
    string? CertificateNumber,
    string? Notes,
    string? Result = null,
    string? FailureReason = null,
    string? PlaceName = null,
    string? PlaceAddress = null,
    int? OdometerKm = null,
    decimal? Amount = null,
    decimal? GstAmount = null,
    string? PaymentMethod = null);

/// <summary>The body of <c>POST /api/vehicles/{id}/records/{recordId}/cost</c>: for a record that has no cost, or whose was removed.</summary>
/// <param name="Amount">Required: what it cost, GST included.</param>
/// <param name="GstAmount">As printed on the receipt, at most the amount.</param>
/// <param name="PaymentMethod"><c>company</c> (when left out) or <c>personal</c>.</param>
public sealed record AddRecordCostRequest(decimal? Amount, decimal? GstAmount = null, string? PaymentMethod = null);

/// <summary>The body of <c>POST /api/vehicles/{id}/odometer-readings</c> (FR-V3); the time is the server's.</summary>
/// <param name="ReadingKm">0 to 2,000,000, and not lower than the vehicle's latest reading (FR-V3a).</param>
public sealed record AddOdometerReadingRequest(int? ReadingKm);
