using FleetCheck.Domain.Common;

namespace FleetCheck.Domain.Vehicles;

/// <summary>A road vehicle of one organisation (SPEC FR-V0, FR-V1; specs/vehicles.md, Demo v1).</summary>
/// <remarks>
/// Only the facts and the operational status are stored here. Compliance status, not road legal and the due items
/// are calculated from the facts and the records (CLAUDE.md, Vehicle status; task 3 of Demo v1).
/// </remarks>
public sealed class Vehicle : Entity, ITenantOwned
{
    // Columns are text; lengths are checked here, not by the database (docs/database.md).
    public const int PlateMaxLength = 10;
    public const int VinLength = 17;
    public const int MakeModelMaxLength = 50;
    public const int MinYear = 1900;
    public const int MaxGvmKg = 100_000;

    /// <exception cref="ArgumentException">A fact is outside its rule (specs/vehicles.md, Demo v1, Data).</exception>
    public Vehicle(
        string plate,
        string? vin,
        string make,
        string model,
        int year,
        string jurisdictionCode,
        VehicleUse use,
        int gvmKg,
        FuelType fuelType,
        DateOnly? firstRegisteredNz,
        DateOnly? firstRegisteredAnywhere,
        OperationalStatus operationalStatus)
    {
        // A new vehicle has no records, so nothing of it can be overdue yet and it may start in service.
        Plate = Make = Model = JurisdictionCode = string.Empty;
        UpdateFacts(plate, vin, make, model, year, jurisdictionCode, use, gvmKg, fuelType, firstRegisteredNz, firstRegisteredAnywhere);
        OperationalStatus = operationalStatus;
    }

    // For EF Core, which sets the stored values.
    private Vehicle()
    {
        Plate = Make = Model = JurisdictionCode = string.Empty;
    }

    public Guid TenantId { get; private set; }

    /// <summary>Upper case, unique in the organisation.</summary>
    public string Plate { get; private set; }

    public string? Vin { get; private set; }

    public string Make { get; private set; }

    public string Model { get; private set; }

    public int Year { get; private set; }

    public string JurisdictionCode { get; private set; }

    public VehicleUse Use { get; private set; }

    public int GvmKg { get; private set; }

    public FuelType FuelType { get; private set; }

    public DateOnly? FirstRegisteredNz { get; private set; }

    public DateOnly? FirstRegisteredAnywhere { get; private set; }

    public OperationalStatus OperationalStatus { get; private set; }

    /// <summary>Replaces the vehicle's facts (FR-V1); the operational status is changed on its own.</summary>
    /// <exception cref="ArgumentException">A fact is outside its rule (specs/vehicles.md, Demo v1, Data).</exception>
    public void UpdateFacts(
        string plate,
        string? vin,
        string make,
        string model,
        int year,
        string jurisdictionCode,
        VehicleUse use,
        int gvmKg,
        FuelType fuelType,
        DateOnly? firstRegisteredNz,
        DateOnly? firstRegisteredAnywhere)
    {
        // Every fact is checked before any is set, so a refused change leaves the vehicle as it was.
        var validPlate = ValidPlate(plate);
        var validVin = ValidVin(vin);
        var validMake = Required(make, MakeModelMaxLength, nameof(make));
        var validModel = Required(model, MakeModelMaxLength, nameof(model));

        // The upper bound, next year, depends on today, which Domain does not read; the request validator checks it.
        if (year < MinYear)
        {
            throw new ArgumentOutOfRangeException(nameof(year), $"A year is {MinYear} or later.");
        }

        if (!Jurisdictions.All.Contains(jurisdictionCode))
        {
            throw new ArgumentException($"Unknown jurisdiction {jurisdictionCode}.", nameof(jurisdictionCode));
        }

        if (gvmKg is < 1 or > MaxGvmKg)
        {
            throw new ArgumentOutOfRangeException(nameof(gvmKg), "GVM is 1 to 100,000 kg.");
        }

        Plate = validPlate;
        Vin = validVin;
        Make = validMake;
        Model = validModel;
        Year = year;
        JurisdictionCode = jurisdictionCode;
        Use = use;
        GvmKg = gvmKg;
        FuelType = fuelType;
        FirstRegisteredNz = firstRegisteredNz;
        FirstRegisteredAnywhere = firstRegisteredAnywhere;
    }

    /// <summary>Sets the operational status, which the Org Admin decides (FR-V9).</summary>
    /// <param name="notRoadLegal">
    /// Whether a critical obligation is overdue now (FR-V7), worked out from the due items by the caller.
    /// </param>
    /// <exception cref="ReturnToServiceBlockedException">
    /// <paramref name="status"/> is <see cref="OperationalStatus.InService"/> while the vehicle is not road legal.
    /// </exception>
    public void ChangeOperationalStatus(OperationalStatus status, bool notRoadLegal)
    {
        // FR-V9: the blocked action is returning a vehicle to service. A vehicle already in service is not taken off
        // the road here (that is the customer's decision), and archiving or taking it off the road is always allowed.
        if (status == OperationalStatus.InService && notRoadLegal)
        {
            throw new ReturnToServiceBlockedException();
        }

        OperationalStatus = status;
    }

    /// <summary>A new manual odometer reading of this vehicle (FR-V3, FR-V3a).</summary>
    /// <param name="latestReadingKm">The vehicle's latest reading, or null when it has none.</param>
    /// <param name="recordedAt">When it was taken, from the server's clock (UTC).</param>
    /// <exception cref="OdometerReadingTooLowException">The reading is lower than the latest one.</exception>
    /// <exception cref="ArgumentException">The reading is outside 0 to 2,000,000 km, or the time is not UTC.</exception>
    public OdometerReading NewReading(int readingKm, int? latestReadingKm, DateTimeOffset recordedAt)
    {
        // FR-V3a: meter changes are not supported in Demo v1, so a lower reading is refused rather than taken as a
        // new meter. The same reading again is allowed: the vehicle has not moved.
        if (readingKm < latestReadingKm)
        {
            throw new OdometerReadingTooLowException(latestReadingKm.Value); // Not null: a comparison with null is false.
        }

        return new OdometerReading(Id, readingKm, recordedAt, OdometerSource.Manual);
    }

    private static string ValidPlate(string plate)
    {
        // Stored upper-case, so "abc123" and "ABC123" are the same plate for the unique index.
        var value = Required(plate, PlateMaxLength, nameof(plate)).ToUpperInvariant();
        return value;
    }

    private static string? ValidVin(string? vin)
    {
        var value = vin?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length == VinLength ? value.ToUpperInvariant() : throw new ArgumentException($"A VIN has {VinLength} characters.", nameof(vin));
    }

    private static string Required(string value, int maxLength, string name)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0 || trimmed.Length > maxLength)
        {
            throw new ArgumentException($"{name} has 1 to {maxLength} characters.", name);
        }

        return trimmed;
    }
}
