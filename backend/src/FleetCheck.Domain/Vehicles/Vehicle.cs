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
        Plate = ValidPlate(plate);
        Vin = ValidVin(vin);
        Make = Required(make, MakeModelMaxLength, nameof(make));
        Model = Required(model, MakeModelMaxLength, nameof(model));

        // The upper bound, next year, depends on today, which Domain does not read; the request validator checks it.
        Year = year >= MinYear ? year : throw new ArgumentOutOfRangeException(nameof(year), $"A year is {MinYear} or later.");
        JurisdictionCode = Jurisdictions.All.Contains(jurisdictionCode)
            ? jurisdictionCode
            : throw new ArgumentException($"Unknown jurisdiction {jurisdictionCode}.", nameof(jurisdictionCode));
        Use = use;
        GvmKg = gvmKg is >= 1 and <= MaxGvmKg ? gvmKg : throw new ArgumentOutOfRangeException(nameof(gvmKg), "GVM is 1 to 100,000 kg.");
        FuelType = fuelType;
        FirstRegisteredNz = firstRegisteredNz;
        FirstRegisteredAnywhere = firstRegisteredAnywhere;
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
