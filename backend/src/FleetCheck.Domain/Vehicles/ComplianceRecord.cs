using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Vehicles;

/// <summary>What an inspection found. A record that is not of an inspection (registration, RUC) is <see cref="Passed"/>.</summary>
public enum InspectionResult
{
    Passed,
    Failed,
}

/// <summary>
/// A WoF, CoF, registration or RUC licence as issued (specs/vehicles.md, Demo v1). Its printed expiry is stored as
/// given and never recalculated (FR-C4a). Only added in Demo v1: a wrong one is corrected by adding a newer one.
/// </summary>
public sealed class ComplianceRecord : Entity, ITenantOwned
{
    public const int CertificateNumberMaxLength = 50;
    public const int NotesMaxLength = 1000;
    public const int FailureReasonMaxLength = 1000;
    public const int PlaceNameMaxLength = 100;
    public const int PlaceAddressMaxLength = 200;

    /// <param name="failureReason">Required for a failed inspection, which has no expiry date; null for a passed one.</param>
    /// <param name="odometerKm">The reading written on the paper, not the vehicle's latest.</param>
    /// <exception cref="ArgumentException">
    /// The record breaks a rule of specs/vehicles.md, Demo v1, Data, or of specs/maintenance-and-usage.md, "Vehicle log", task 1.
    /// </exception>
    public ComplianceRecord(
        Guid vehicleId,
        ObligationCode obligationCode,
        DateOnly issuedOn,
        DateOnly? expiryDate,
        int? endOdometerKm,
        string? certificateNumber,
        string? notes,
        InspectionResult result = InspectionResult.Passed,
        string? failureReason = null,
        string? placeName = null,
        string? placeAddress = null,
        int? odometerKm = null)
    {
        // RUC is limited by distance (the licence's end reading); the others by a printed expiry date. Never both.
        if (result == InspectionResult.Failed)
        {
            if (!CanFail(obligationCode) || expiryDate is not null || endOdometerKm is not null || string.IsNullOrWhiteSpace(failureReason))
            {
                throw new ArgumentException("Only a WoF or CoF can be failed, with a reason and no expiry date.", nameof(result));
            }
        }
        else if (!string.IsNullOrWhiteSpace(failureReason))
        {
            throw new ArgumentException("A passed record has no failure reason.", nameof(failureReason));
        }
        else if (obligationCode == ObligationCode.Ruc)
        {
            if (expiryDate is not null || endOdometerKm is null or < 0)
            {
                throw new ArgumentException("A RUC licence has an end odometer reading and no expiry date.", nameof(obligationCode));
            }
        }
        else if (expiryDate is null || expiryDate < issuedOn || endOdometerKm is not null)
        {
            throw new ArgumentException("This record has an expiry date on or after its issue date, and no end reading.", nameof(expiryDate));
        }

        if (odometerKm is < 0 or > OdometerReading.MaxReadingKm)
        {
            throw new ArgumentException("The reading is outside the range of a reading.", nameof(odometerKm));
        }

        VehicleId = vehicleId;
        ObligationCode = obligationCode;
        IssuedOn = issuedOn;
        ExpiryDate = expiryDate;
        EndOdometerKm = endOdometerKm;
        CertificateNumber = Optional(certificateNumber, CertificateNumberMaxLength, nameof(certificateNumber));
        Notes = Optional(notes, NotesMaxLength, nameof(notes));
        Result = result;
        FailureReason = Optional(failureReason, FailureReasonMaxLength, nameof(failureReason));
        PlaceName = Optional(placeName, PlaceNameMaxLength, nameof(placeName));
        PlaceAddress = Optional(placeAddress, PlaceAddressMaxLength, nameof(placeAddress));
        OdometerKm = odometerKm;
    }

    // For EF Core, which sets the stored values.
    private ComplianceRecord()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid VehicleId { get; private set; }

    public ObligationCode ObligationCode { get; private set; }

    public DateOnly IssuedOn { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public int? EndOdometerKm { get; private set; }

    public string? CertificateNumber { get; private set; }

    public string? Notes { get; private set; }

    public InspectionResult Result { get; private set; }

    public string? FailureReason { get; private set; }

    /// <summary>Who did the inspection.</summary>
    public string? PlaceName { get; private set; }

    public string? PlaceAddress { get; private set; }

    public int? OdometerKm { get; private set; }

    /// <summary>Only an inspection has a result: registration and RUC are bought, not passed.</summary>
    public static bool CanFail(ObligationCode obligation) => obligation is ObligationCode.Wof or ObligationCode.Cof;

    private static string? Optional(string? value, int maxLength, string name)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= maxLength ? trimmed : throw new ArgumentException($"{name} has at most {maxLength} characters.", name);
    }
}
