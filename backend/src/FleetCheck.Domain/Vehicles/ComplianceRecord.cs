using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Vehicles;

/// <summary>
/// A WoF, CoF, registration or RUC licence as issued (specs/vehicles.md, Demo v1). Its printed expiry is stored as
/// given and never recalculated (FR-C4a). Only added in Demo v1: a wrong one is corrected by adding a newer one.
/// </summary>
public sealed class ComplianceRecord : Entity, ITenantOwned
{
    public const int CertificateNumberMaxLength = 50;
    public const int NotesMaxLength = 1000;

    /// <exception cref="ArgumentException">The record breaks a rule of specs/vehicles.md, Demo v1, Data.</exception>
    public ComplianceRecord(
        Guid vehicleId,
        ObligationCode obligationCode,
        DateOnly issuedOn,
        DateOnly? expiryDate,
        int? endOdometerKm,
        string? certificateNumber,
        string? notes)
    {
        // RUC is limited by distance (the licence's end reading); the others by a printed expiry date. Never both.
        if (obligationCode == ObligationCode.Ruc)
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

        VehicleId = vehicleId;
        ObligationCode = obligationCode;
        IssuedOn = issuedOn;
        ExpiryDate = expiryDate;
        EndOdometerKm = endOdometerKm;
        CertificateNumber = Optional(certificateNumber, CertificateNumberMaxLength, nameof(certificateNumber));
        Notes = Optional(notes, NotesMaxLength, nameof(notes));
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
