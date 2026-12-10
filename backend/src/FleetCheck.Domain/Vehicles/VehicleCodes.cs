namespace FleetCheck.Domain.Vehicles;

/// <summary>A vehicle's operational status (FR-V9), set by people; compliance and review status are calculated.</summary>
public enum OperationalStatus
{
    InService,
    OffRoad,
    Archived,
}

/// <summary>What the vehicle is used for (specs/vehicles.md, Demo v1); a light rental needs a CoF instead of a WoF.</summary>
public enum VehicleUse
{
    Private,
    Rental,
    Commercial,
}

/// <summary>The vehicle's fuel; diesel and electric vehicles pay road user charges in NZ.</summary>
public enum FuelType
{
    Petrol,
    Diesel,
    Electric,
    Hybrid,
    Other,
}

/// <summary>The obligations a compliance record can be for in Demo v1 (specs/compliance-engine.md, Demo v1).</summary>
public enum ObligationCode
{
    Wof,
    Cof,
    Rego,
    Ruc,
}

/// <summary>Where an odometer reading came from (FR-G5); telematics comes after Demo v1.</summary>
public enum OdometerSource
{
    Manual,
    Import,
}

/// <summary>The jurisdictions a vehicle can be registered in during Demo v1 (specs/vehicles.md, Demo v1).</summary>
public static class Jurisdictions
{
    public const string NewZealand = "NZ";
    public const string NewSouthWales = "AU-NSW";

    public static IReadOnlyList<string> All { get; } = [NewZealand, NewSouthWales];
}
