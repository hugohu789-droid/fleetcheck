using FleetCheck.Application.Demo;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Infrastructure.Demo;

/// <summary>
/// A few vehicles for each shared test organisation, so the Vehicles pages show data (specs/vehicles.md, Demo v1,
/// part 1). The full demo set, with dates relative to the seed day, comes with task 5 (specs/demo-data.md). Plates,
/// VINs and numbers are made up.
/// </summary>
internal static class DemoVehicles
{
    public sealed record Seed(Vehicle Vehicle, IReadOnlyList<RecordSeed> Records, IReadOnlyList<int> ReadingsKm);

    public sealed record RecordSeed(ObligationCode Code, DateOnly IssuedOn, DateOnly? ExpiryDate, int? EndOdometerKm, string? CertificateNumber);

    public static IReadOnlyList<Seed> For(string organisation) => organisation switch
    {
        DemoAccounts.OrganisationA =>
        [
            new(
                Vehicle("KFT101", "Isuzu", "FVR 900", 2019, VehicleUse.Commercial, 15_000, FuelType.Diesel, new DateOnly(2019, 3, 14)),
                [
                    Rego(new DateOnly(2026, 3, 14), new DateOnly(2027, 3, 13)),
                    Cof(new DateOnly(2026, 6, 2), new DateOnly(2026, 12, 2), "COF-20431"),
                    Ruc(new DateOnly(2026, 9, 1), 412_000, "RUC-88120"),
                ],
                [398_200, 405_900, 409_350]),
            new(
                Vehicle("KFT202", "Toyota", "Hilux", 2022, VehicleUse.Commercial, 3_210, FuelType.Diesel, new DateOnly(2022, 8, 5)),
                [
                    Rego(new DateOnly(2026, 8, 5), new DateOnly(2027, 8, 4)),
                    Wof(new DateOnly(2026, 8, 20), new DateOnly(2027, 8, 20), "WOF-55102"),
                    Ruc(new DateOnly(2026, 10, 12), 96_000, "RUC-90211"),
                ],
                [88_400, 94_750]),
            new(
                Vehicle("KFT303", "Mazda", "CX-5", 2018, VehicleUse.Private, 2_050, FuelType.Petrol, new DateOnly(2018, 1, 22)),
                [
                    Rego(new DateOnly(2026, 1, 22), new DateOnly(2027, 1, 21)),
                    Wof(new DateOnly(2026, 1, 10), new DateOnly(2027, 1, 10), "WOF-31877"),
                ],
                [121_300]),
        ],
        DemoAccounts.OrganisationB =>
        [
            new(
                Vehicle("HBR410", "Toyota", "Corolla", 2023, VehicleUse.Rental, 1_750, FuelType.Hybrid, new DateOnly(2023, 2, 9)),
                [
                    Rego(new DateOnly(2026, 2, 9), new DateOnly(2027, 2, 8)),
                    Cof(new DateOnly(2026, 7, 15), new DateOnly(2027, 7, 15), "COF-71230"),
                ],
                [54_800, 61_020]),
            new(
                Vehicle("HBR520", "Ford", "Transit", 2021, VehicleUse.Rental, 3_500, FuelType.Diesel, new DateOnly(2021, 11, 30)),
                [
                    Rego(new DateOnly(2025, 11, 30), new DateOnly(2026, 11, 29)),
                    Cof(new DateOnly(2026, 5, 4), new DateOnly(2027, 5, 4), "COF-66019"),
                    Ruc(new DateOnly(2026, 8, 18), 150_000, "RUC-70344"),
                ],
                [139_600, 148_900]),
            new(
                Vehicle("NSW7AB", "Hyundai", "i30", 2022, VehicleUse.Rental, 1_820, FuelType.Petrol, null, Jurisdictions.NewSouthWales),
                [Rego(new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31))],
                [38_200]),
        ],
        _ => [],
    };

    private static Vehicle Vehicle(
        string plate, string make, string model, int year, VehicleUse use, int gvmKg, FuelType fuel, DateOnly? firstRegisteredNz,
        string jurisdiction = Jurisdictions.NewZealand) =>
        new(plate, null, make, model, year, jurisdiction, use, gvmKg, fuel, firstRegisteredNz, firstRegisteredNz, OperationalStatus.InService);

    private static RecordSeed Rego(DateOnly issued, DateOnly expiry) => new(ObligationCode.Rego, issued, expiry, null, null);

    private static RecordSeed Wof(DateOnly issued, DateOnly expiry, string number) => new(ObligationCode.Wof, issued, expiry, null, number);

    private static RecordSeed Cof(DateOnly issued, DateOnly expiry, string number) => new(ObligationCode.Cof, issued, expiry, null, number);

    private static RecordSeed Ruc(DateOnly issued, int endKm, string number) => new(ObligationCode.Ruc, issued, null, endKm, number);
}
