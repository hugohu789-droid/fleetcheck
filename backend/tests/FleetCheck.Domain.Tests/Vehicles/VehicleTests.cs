using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Tests.Vehicles;

/// <summary>
/// specs/vehicles.md, Demo v1, part 2: editing a vehicle's facts keeps the rules of the Data section, the operational
/// status cannot return to service while the vehicle is not road legal (FR-V7, FR-V9), and a lower odometer reading
/// is refused (FR-V3a).
/// </summary>
public class VehicleTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 11, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EditingTheFactsTrimsThemAndStoresThePlateAndVinUpperCase()
    {
        var vehicle = NewVehicle();

        vehicle.UpdateFacts(
            " xyz 9 ", " 1hgcm82633a004352 ", " Ford ", " Ranger ", 2024, Jurisdictions.NewSouthWales, VehicleUse.Rental,
            2_500, FuelType.Petrol, null, new DateOnly(2023, 12, 1));

        Assert.Equal(
            ("XYZ 9", "1HGCM82633A004352", "Ford", "Ranger", 2024, "AU-NSW", VehicleUse.Rental, 2_500, FuelType.Petrol),
            (vehicle.Plate, vehicle.Vin, vehicle.Make, vehicle.Model, vehicle.Year, vehicle.JurisdictionCode, vehicle.Use, vehicle.GvmKg, vehicle.FuelType));
        Assert.Equal((null, new DateOnly(2023, 12, 1)), (vehicle.FirstRegisteredNz, vehicle.FirstRegisteredAnywhere));
        Assert.Equal(OperationalStatus.OffRoad, vehicle.OperationalStatus);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankVinIsNone(string? vin)
    {
        var vehicle = NewVehicle();

        vehicle.UpdateFacts("ABC1", vin, "Ford", "Ranger", 2024, "NZ", VehicleUse.Private, 2_500, FuelType.Petrol, null, null);

        Assert.Null(vehicle.Vin);
    }

    public static TheoryData<string, Action<Vehicle>> BrokenFacts => new()
    {
        { "plate", v => Update(v, plate: " ") },
        { "plate", v => Update(v, plate: "ABCDEFGHIJK") },
        { "vin", v => Update(v, vin: "1HGCM82633A00435") },
        { "make", v => Update(v, make: "") },
        { "make", v => Update(v, make: new string('m', 51)) },
        { "model", v => Update(v, model: new string('m', 51)) },
        { "year", v => Update(v, year: 1899) },
        { "jurisdictionCode", v => Update(v, jurisdiction: "AU-VIC") },
        { "gvmKg", v => Update(v, gvmKg: 0) },
        { "gvmKg", v => Update(v, gvmKg: 100_001) },
    };

    [Theory]
    [MemberData(nameof(BrokenFacts))]
    public void AFactOutsideItsRuleIsRefusedAndNothingChanges(string parameter, Action<Vehicle> update)
    {
        var vehicle = NewVehicle();

        var refused = Assert.ThrowsAny<ArgumentException>(() => update(vehicle));

        Assert.Equal(parameter, refused.ParamName);
        Assert.Equal(("KFT101", "Isuzu", 2019, 7_500), (vehicle.Plate, vehicle.Make, vehicle.Year, vehicle.GvmKg));
    }

    [Theory]
    [InlineData(OperationalStatus.InService)]
    [InlineData(OperationalStatus.OffRoad)]
    [InlineData(OperationalStatus.Archived)]
    public void ARoadLegalVehicleTakesAnyStatus(OperationalStatus status)
    {
        var vehicle = NewVehicle();

        vehicle.ChangeOperationalStatus(status, notRoadLegal: false);

        Assert.Equal(status, vehicle.OperationalStatus);
    }

    [Fact]
    public void AVehicleThatIsNotRoadLegalCannotReturnToService()
    {
        var vehicle = NewVehicle();

        Assert.Throws<ReturnToServiceBlockedException>(() => vehicle.ChangeOperationalStatus(OperationalStatus.InService, notRoadLegal: true));
        Assert.Equal(OperationalStatus.OffRoad, vehicle.OperationalStatus);
    }

    [Theory]
    [InlineData(OperationalStatus.OffRoad)]
    [InlineData(OperationalStatus.Archived)]
    public void AVehicleThatIsNotRoadLegalCanStillBeTakenOffTheRoadOrArchived(OperationalStatus status)
    {
        var vehicle = NewVehicle(OperationalStatus.InService);

        vehicle.ChangeOperationalStatus(status, notRoadLegal: true);

        Assert.Equal(status, vehicle.OperationalStatus);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(null, 2_000_000)]
    [InlineData(150_000, 150_000)] // The same reading again: the vehicle has not moved.
    [InlineData(150_000, 150_001)]
    public void AReadingNotLowerThanTheLatestIsTaken(int? latest, int readingKm)
    {
        var vehicle = NewVehicle();

        var reading = vehicle.NewReading(readingKm, latest, _now);

        Assert.Equal((vehicle.Id, readingKm, _now, OdometerSource.Manual), (reading.VehicleId, reading.ReadingKm, reading.RecordedAt, reading.Source));
    }

    [Fact]
    public void AReadingLowerThanTheLatestIsRefused()
    {
        var vehicle = NewVehicle();

        var refused = Assert.Throws<OdometerReadingTooLowException>(() => vehicle.NewReading(149_999, 150_000, _now));

        Assert.Equal(150_000, refused.LatestReadingKm);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2_000_001)]
    public void AReadingOutsideItsRangeIsRefused(int readingKm) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewVehicle().NewReading(readingKm, null, _now));

    private static Vehicle NewVehicle(OperationalStatus status = OperationalStatus.OffRoad) =>
        new("kft101", null, "Isuzu", "NPR", 2019, Jurisdictions.NewZealand, VehicleUse.Commercial, 7_500, FuelType.Diesel, null, null, status);

    private static void Update(
        Vehicle vehicle,
        string plate = "KFT101",
        string? vin = null,
        string make = "Isuzu",
        string model = "NPR",
        int year = 2019,
        string jurisdiction = Jurisdictions.NewZealand,
        int gvmKg = 7_500) =>
        vehicle.UpdateFacts(plate, vin, make, model, year, jurisdiction, VehicleUse.Commercial, gvmKg, FuelType.Diesel, null, null);
}
