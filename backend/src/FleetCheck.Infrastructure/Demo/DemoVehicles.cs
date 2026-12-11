using FleetCheck.Application.Demo;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Infrastructure.Demo;

/// <summary>
/// The vehicles of the two shared test organisations, which tell the demo story (specs/demo-data.md, Data). Every
/// date is counted from <c>today</c>, the organisation's date when the seed runs, so the statuses read right on the
/// day: "expiry today plus 12 days" is due soon whenever it is seeded. Plates, VINs, makes and numbers are made up.
/// </summary>
/// <remarks>
/// The statuses named in the comments are what the Demo v1 rules give (specs/compliance-engine.md, Demo v1): due
/// soon is within 30 days or 1,000 km, overdue is after the expiry day or at the end reading.
/// </remarks>
internal static class DemoVehicles
{
    public sealed record Seed(Vehicle Vehicle, IReadOnlyList<RecordSeed> Records, IReadOnlyList<int> ReadingsKm);

    public sealed record RecordSeed(ObligationCode Code, DateOnly IssuedOn, DateOnly? ExpiryDate, int? EndOdometerKm, string? CertificateNumber);

    // Vehicles first registered in New Zealand from this day have their first WoF 4 years later (9.0, new vehicle).
    private static readonly DateOnly _newVehicleRuleStart = new(2026, 11, 1);

    public static IReadOnlyList<Seed> For(string organisation, DateOnly today) => organisation switch
    {
        DemoAccounts.OrganisationA => KauriFreight(today),
        DemoAccounts.OrganisationB => HarbourRentals(today),
        _ => [],
    };

    // NZ freight: heavy trucks on CoF and RUC, light commercial vehicles on WoF.
    private static List<Seed> KauriFreight(DateOnly today)
    {
        // An EV first registered after the new vehicle rule started, about six weeks ago: no WoF record, its first
        // WoF is due from its first registration.
        var evRegistered = Max(_newVehicleRuleStart, today.AddDays(-40));
        return
        [
            // Heavy truck: RUC due soon by distance (650 km left), the rest OK.
            new(
                Truck("KFT101", "Isuzu", "FVR 900", 2019, 15_000, new DateOnly(2019, 3, 14)),
                [.. Rego(today.AddDays(190)), .. Cof(today.AddDays(120), "COF-204"), .. Ruc(today, 412_000, "RUC-881")],
                Readings(411_350, 2_900)),

            // Heavy truck: all OK.
            new(
                Truck("KFT112", "Hino", "500 FD", 2020, 11_000, new DateOnly(2020, 7, 2)),
                [.. Rego(today.AddDays(260)), .. Cof(today.AddDays(75), "COF-318"), .. Ruc(today, 268_000, "RUC-902")],
                Readings(259_400, 2_400)),

            // Diesel ute: all OK.
            new(
                Light("KFT202", "Toyota", "Hilux", 2022, VehicleUse.Commercial, 3_210, FuelType.Diesel, new DateOnly(2022, 8, 5)),
                [.. Rego(today.AddDays(235)), .. Wof(today.AddDays(250), "WOF-551"), .. Ruc(today, 102_000, "RUC-905")],
                Readings(94_750, 1_600)),

            // Van: WoF ran out 9 days ago, so it is overdue and not road legal (the walkthrough's step 2).
            new(
                Light("KFT215", "Ford", "Transit Custom", 2017, VehicleUse.Commercial, 3_200, FuelType.Diesel, new DateOnly(2017, 5, 19)),
                [.. Rego(today.AddDays(140)), .. Wof(today.AddDays(-9), "WOF-472"), .. Ruc(today, 176_000, "RUC-640")],
                Readings(168_900, 1_800)),

            // Car: registration due in about two weeks.
            new(
                Light("KFT303", "Mazda", "CX-5", 2018, VehicleUse.Private, 2_050, FuelType.Petrol, new DateOnly(2018, 1, 22)),
                [.. Rego(today.AddDays(13)), .. Wof(today.AddDays(160), "WOF-318")],
                Readings(121_300, 1_100)),

            // New EV: no WoF record (due from first registration), RUC by distance, both OK.
            new(
                Light("KFT404", "BYD", "Atto 3", evRegistered.Year, VehicleUse.Commercial, 2_160, FuelType.Electric, evRegistered),
                [Record(ObligationCode.Rego, evRegistered, evRegistered.AddYears(1).AddDays(-1), null), new(ObligationCode.Ruc, evRegistered, null, 10_000, "RUC-1077")],
                [600, 1_450, 2_380]),

            // Ute with no registration record: missing data, so its status is unknown.
            new(
                Light("KFT520", "Nissan", "Navara", 2016, VehicleUse.Commercial, 3_010, FuelType.Diesel, new DateOnly(2016, 9, 8)),
                [.. Wof(today.AddDays(95), "WOF-660"), .. Ruc(today, 214_000, "RUC-512")],
                Readings(205_200, 1_500)),

            // Sold last year: archived, kept for its history.
            new(
                new Vehicle("KFT099", null, "Mitsubishi", "Canter", 2012, Jurisdictions.NewZealand, VehicleUse.Commercial, 7_500, FuelType.Diesel,
                    new DateOnly(2012, 4, 3), new DateOnly(2012, 4, 3), OperationalStatus.Archived),
                [.. Rego(today.AddDays(-200)), .. Cof(today.AddDays(-230), "COF-091"), .. Ruc(today.AddDays(-230), 388_000, "RUC-330")],
                Readings(386_100, 2_000, months: 3)),
        ];
    }

    // NZ rentals and a Sydney branch: light rentals are on CoF A instead of a WoF (specs/compliance-engine.md, cof).
    private static List<Seed> HarbourRentals(DateOnly today) =>
    [
        // Rental car: all OK.
        new(
            Light("HBR410", "Toyota", "Corolla", 2023, VehicleUse.Rental, 1_750, FuelType.Hybrid, new DateOnly(2023, 2, 9)),
            [.. Rego(today.AddDays(55)), .. Cof(today.AddDays(140), "COF-712")],
            Readings(61_020, 2_200)),

        // Rental car: CoF due in 18 days.
        new(
            Light("HBR411", "Toyota", "Corolla", 2023, VehicleUse.Rental, 1_750, FuelType.Hybrid, new DateOnly(2023, 2, 9)),
            [.. Rego(today.AddDays(55)), .. Cof(today.AddDays(18), "COF-713")],
            Readings(58_640, 2_100)),

        // Rental van, light, on CoF A and RUC: all OK.
        new(
            Light("HBR520", "Ford", "Transit", 2021, VehicleUse.Rental, 3_500, FuelType.Diesel, new DateOnly(2021, 11, 30)),
            [.. Rego(today.AddDays(320)), .. Cof(today.AddDays(100), "COF-660"), .. Ruc(today, 158_000, "RUC-703")],
            Readings(148_900, 2_600)),

        // Rental EV: RUC by distance, all OK.
        new(
            Light("HBR610", "Hyundai", "Kona Electric", 2024, VehicleUse.Rental, 2_170, FuelType.Electric, new DateOnly(2024, 6, 12)),
            [.. Rego(today.AddDays(180)), .. Cof(today.AddDays(70), "COF-784"), .. Ruc(today, 48_000, "RUC-815")],
            Readings(41_300, 1_900)),

        // Sydney: registration only, OK.
        new(
            Light("NSW7AB", "Hyundai", "i30", 2022, VehicleUse.Rental, 1_820, FuelType.Petrol, null, Jurisdictions.NewSouthWales),
            [.. Rego(today.AddDays(110))],
            Readings(38_200, 1_700)),

        // Sydney: registration due in 21 days.
        new(
            Light("NSW2CD", "Toyota", "RAV4", 2021, VehicleUse.Rental, 2_250, FuelType.Hybrid, null, Jurisdictions.NewSouthWales),
            [.. Rego(today.AddDays(21))],
            Readings(72_450, 2_000)),

        // Off the road since its CoF ran out 25 days ago: overdue and not road legal.
        new(
            new Vehicle("HBR300", null, "Toyota", "Hiace", 2015, Jurisdictions.NewZealand, VehicleUse.Rental, 3_300, FuelType.Diesel,
                new DateOnly(2015, 10, 1), new DateOnly(2015, 10, 1), OperationalStatus.OffRoad),
            [.. Rego(today.AddDays(75)), .. Cof(today.AddDays(-25), "COF-530"), .. Ruc(today, 301_000, "RUC-277")],
            Readings(296_800, 1_400)),
    ];

    private static Vehicle Truck(string plate, string make, string model, int year, int gvmKg, DateOnly firstRegisteredNz) =>
        Light(plate, make, model, year, VehicleUse.Commercial, gvmKg, FuelType.Diesel, firstRegisteredNz);

    private static Vehicle Light(
        string plate, string make, string model, int year, VehicleUse use, int gvmKg, FuelType fuel, DateOnly? firstRegisteredNz,
        string jurisdiction = Jurisdictions.NewZealand) =>
        new(plate, null, make, model, year, jurisdiction, use, gvmKg, fuel, firstRegisteredNz, firstRegisteredNz, OperationalStatus.InService);

    // Three yearly registrations, the latest ending on `latestExpiry`. Registration records carry no number.
    private static IEnumerable<RecordSeed> Rego(DateOnly latestExpiry) =>
        History(ObligationCode.Rego, latestExpiry, months: 12, count: 3, number: null);

    // Three yearly WoFs, the latest ending on `latestExpiry`.
    private static IEnumerable<RecordSeed> Wof(DateOnly latestExpiry, string number) =>
        History(ObligationCode.Wof, latestExpiry, months: 12, count: 3, number);

    // Three six-monthly CoFs, the latest ending on `latestExpiry`.
    private static IEnumerable<RecordSeed> Cof(DateOnly latestExpiry, string number) =>
        History(ObligationCode.Cof, latestExpiry, months: 6, count: 3, number);

    // Three RUC licences of 10,000 km each, the latest ending at `latestEndKm` and bought 40 days before `today`.
    private static IEnumerable<RecordSeed> Ruc(DateOnly today, int latestEndKm, string number) =>
        Enumerable.Range(0, 3).Reverse().Select(i =>
            new RecordSeed(ObligationCode.Ruc, today.AddDays(-40 - (90 * i)), null, latestEndKm - (10_000 * i), $"{number}{3 - i}"));

    // Oldest first: each record is issued the day after the previous one expired, as a renewal would be.
    private static IEnumerable<RecordSeed> History(ObligationCode code, DateOnly latestExpiry, int months, int count, string? number) =>
        Enumerable.Range(0, count).Reverse().Select(i =>
        {
            var expiry = latestExpiry.AddMonths(-months * i);
            return Record(code, expiry.AddMonths(-months).AddDays(1), expiry, number is null ? null : $"{number}{count - i}");
        });

    private static RecordSeed Record(ObligationCode code, DateOnly issuedOn, DateOnly expiry, string? number) =>
        new(code, issuedOn, expiry, null, number);

    // Five readings a month apart, oldest first, ending at `latestKm`, about `monthlyKm` apart.
    private static int[] Readings(int latestKm, int monthlyKm, int months = 1) =>
        [.. Enumerable.Range(0, 5).Reverse().Select(i => latestKm - (monthlyKm * months * i))];

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
}
