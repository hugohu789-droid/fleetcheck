using FleetCheck.Domain.Compliance;
using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Tests.Compliance;

/// <summary>
/// specs/compliance-engine.md, Demo v1: each row of the Rules table with and without a record (criterion 1), the
/// status boundaries (2), which obligations apply (3), the printed expiry kept after the 1 November 2026 rule change
/// (4, FR-C5's named test) and the latest record by issue date (5).
/// </summary>
/// <remarks>
/// Sources, as cited in <see cref="ComplianceRules"/>: NZTA's WoF, CoF, vehicle licensing and RUC pages, and Transport
/// for NSW's vehicle registration page.
/// </remarks>
public class ComplianceEngineTests
{
    private static readonly DateOnly _today = new(2026, 12, 12);

    private static readonly VehicleFacts _car = new(
        Jurisdictions.NewZealand, VehicleUse.Private, 2_000, FuelType.Petrol, new DateOnly(2018, 1, 22), new DateOnly(2018, 1, 22));

    [Fact]
    public void RegistrationIsDueOnTheLatestRecordsExpiry()
    {
        var items = Evaluate(_car, Rego(new DateOnly(2026, 3, 1), new DateOnly(2027, 2, 28), "L-1"));

        var rego = Item(items, ObligationCode.Rego);
        Assert.Equal((DueItemStatus.Ok, new DateOnly(2027, 2, 28), (int?)null, (string?)null), (rego.Status, rego.DueDate, rego.DueOdometerKm, rego.MissingFact));
        Assert.Equal("nz.rego", rego.Rule.Code);
        Assert.Equal("Registration expires on 28 February 2027 (Registration record L-1, issued 1 March 2026).", rego.Reason);
    }

    [Fact]
    public void NoRegistrationRecordIsMissingTheExpiryDate()
    {
        var rego = Item(Evaluate(_car), ObligationCode.Rego);

        Assert.Equal((DueItemStatus.MissingData, (DateOnly?)null, "registration expiry date"), (rego.Status, rego.DueDate, rego.MissingFact));
        Assert.Equal("No Registration record: enter the registration expiry date.", rego.Reason);
    }

    [Fact]
    public void AWofIsDueOnItsPrintedExpiry()
    {
        var wof = Item(Evaluate(_car, Wof(new DateOnly(2026, 6, 1), new DateOnly(2027, 6, 1), "W-9")), ObligationCode.Wof);

        Assert.Equal((DueItemStatus.Ok, new DateOnly(2027, 6, 1)), (wof.Status, wof.DueDate));
        Assert.Equal("WoF expires on 1 June 2027 (WoF record W-9, issued 1 June 2026).", wof.Reason);
    }

    [Theory]
    [InlineData(0, "expires")] // The expiry day itself is still valid.
    [InlineData(-1, "expired")]
    public void TheReasonSaysExpiredFromTheDayAfterTheExpiry(int daysFromToday, string verb)
    {
        var expiry = _today.AddDays(daysFromToday);
        var wof = Item(Evaluate(_car, Wof(expiry.AddYears(-1), expiry, "W-9")), ObligationCode.Wof);

        Assert.StartsWith($"WoF {verb} on ", wof.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AFailedWofLeavesTheEarlierPrintedExpiryAsItStands()
    {
        var passed = Wof(new DateOnly(2026, 6, 1), new DateOnly(2027, 6, 1), "W-9");
        var failed = new RecordFacts(ObligationCode.Wof, new DateOnly(2026, 12, 1), null, null, "W-10", Failed: true);

        Assert.Equal(Evaluate(_car, passed), Evaluate(_car, passed, failed));
        Assert.Equal(Evaluate(_car), Evaluate(_car, failed));
    }

    [Fact]
    public void NoWofRecordForAnOlderVehicleIsMissingTheLastExpiry()
    {
        var wof = Item(Evaluate(_car), ObligationCode.Wof);

        Assert.Equal((DueItemStatus.MissingData, "last WoF expiry date"), (wof.Status, wof.MissingFact));
    }

    [Fact]
    public void NoWofRecordAndNoFirstRegistrationIsMissingTheLastExpiry()
    {
        var wof = Item(Evaluate(_car with { FirstRegisteredNz = null, FirstRegisteredAnywhere = null }), ObligationCode.Wof);

        Assert.Equal((DueItemStatus.MissingData, "last WoF expiry date"), (wof.Status, wof.MissingFact));
    }

    [Fact]
    public void ANewVehicleFirstRegisteredOnTheChangeDateHasItsSecondWofFourYearsLater()
    {
        var wof = Item(Evaluate(Registered(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1))), ObligationCode.Wof);

        Assert.Equal((DueItemStatus.Ok, new DateOnly(2030, 11, 1)), (wof.Status, wof.DueDate));
        Assert.Equal(
            "Second WoF is due on 1 November 2030, 4 years after first registration on 1 November 2026 "
            + "(light vehicle inspection changes from 1 November 2026).",
            wof.Reason);
    }

    [Fact]
    public void AVehicleFirstRegisteredTheDayBeforeTheChangeGetsNoCalculatedWof()
    {
        var wof = Item(Evaluate(Registered(new DateOnly(2026, 10, 31), new DateOnly(2026, 10, 31))), ObligationCode.Wof);

        Assert.Equal(DueItemStatus.MissingData, wof.Status);
    }

    [Fact]
    public void AnImportFirstRegisteredOverseasBeforeTheChangeGetsNoCalculatedWof()
    {
        // NZTA: the interval counts from first registration "here or overseas" (Hugo, 2026-12-11).
        var import = Registered(new DateOnly(2026, 11, 20), new DateOnly(2021, 3, 1));

        Assert.Equal(DueItemStatus.MissingData, Item(Evaluate(import), ObligationCode.Wof).Status);
    }

    [Fact]
    public void WithNoOverseasDateTheNzRegistrationIsUsed()
    {
        var wof = Item(Evaluate(Registered(new DateOnly(2026, 11, 20), null)), ObligationCode.Wof);

        Assert.Equal(new DateOnly(2030, 11, 20), wof.DueDate);
    }

    [Fact]
    public void ARecordWinsOverTheNewVehicleCalculation()
    {
        // FR-C4a: a date is calculated from rules only when no record gives one.
        var newCar = Registered(new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20));

        var wof = Item(Evaluate(newCar, Wof(new DateOnly(2026, 11, 20), new DateOnly(2027, 5, 20))), ObligationCode.Wof);

        Assert.Equal(new DateOnly(2027, 5, 20), wof.DueDate);
    }

    [Fact]
    public void ACofIsDueOnItsPrintedExpiry()
    {
        var truck = _car with { GvmKg = 15_000 };

        var cof = Item(Evaluate(truck, Cof(new DateOnly(2026, 6, 2), new DateOnly(2026, 12, 2))), ObligationCode.Cof);

        Assert.Equal((DueItemStatus.Overdue, new DateOnly(2026, 12, 2)), (cof.Status, cof.DueDate));
        Assert.Equal("nz.cof", cof.Rule.Code);
    }

    [Fact]
    public void NoCofRecordIsMissingTheLastExpiry()
    {
        var cof = Item(Evaluate(_car with { GvmKg = 15_000 }), ObligationCode.Cof);

        Assert.Equal((DueItemStatus.MissingData, "last CoF expiry date"), (cof.Status, cof.MissingFact));
    }

    [Fact]
    public void RucIsDueAtTheLatestLicencesEndReading()
    {
        var ute = _car with { FuelType = FuelType.Diesel };

        var ruc = Item(EvaluateWithReading(ute, 94_750, Ruc(new DateOnly(2026, 10, 12), 96_000, "R-1")), ObligationCode.Ruc);

        Assert.Equal((DueItemStatus.Ok, (DateOnly?)null, (int?)96_000), (ruc.Status, ruc.DueDate, ruc.DueOdometerKm));
        Assert.Equal("RUC licence ends at 96,000 km (RUC record R-1, issued 12 October 2026); latest reading 94,750 km.", ruc.Reason);
    }

    [Fact]
    public void NoRucRecordIsMissingTheEndReading()
    {
        var ruc = Item(EvaluateWithReading(_car with { FuelType = FuelType.Electric }, 10_000), ObligationCode.Ruc);

        Assert.Equal((DueItemStatus.MissingData, (int?)null, "RUC licence end reading"), (ruc.Status, ruc.DueOdometerKm, ruc.MissingFact));
    }

    [Fact]
    public void ARucVehicleWithNoReadingIsMissingAReadingButKeepsTheEndReading()
    {
        var ruc = Item(EvaluateWithReading(_car with { FuelType = FuelType.Diesel }, null, Ruc(new DateOnly(2026, 10, 12), 96_000)), ObligationCode.Ruc);

        Assert.Equal((DueItemStatus.MissingData, (int?)96_000, "odometer reading"), (ruc.Status, ruc.DueOdometerKm, ruc.MissingFact));
    }

    [Theory]
    [InlineData("2027-01-11", DueItemStatus.DueSoon)] // Today is 30 days before: due soon.
    [InlineData("2027-01-12", DueItemStatus.Ok)] // 31 days before: ok.
    [InlineData("2026-12-12", DueItemStatus.DueSoon)] // The expiry day itself is still valid.
    [InlineData("2026-12-11", DueItemStatus.Overdue)] // The day after the expiry.
    public void DateBoundaries(string expiry, DueItemStatus expected)
    {
        var wof = Item(Evaluate(_car, Wof(new DateOnly(2026, 1, 1), DateOnly.Parse(expiry, System.Globalization.CultureInfo.InvariantCulture))), ObligationCode.Wof);

        Assert.Equal(expected, wof.Status);
    }

    [Theory]
    [InlineData(95_000, DueItemStatus.DueSoon)] // 1,000 km before the end reading.
    [InlineData(94_999, DueItemStatus.Ok)] // 1,001 km before.
    [InlineData(96_000, DueItemStatus.Overdue)] // At the end reading.
    [InlineData(96_500, DueItemStatus.Overdue)]
    public void DistanceBoundaries(int readingKm, DueItemStatus expected)
    {
        var ruc = Item(EvaluateWithReading(_car with { FuelType = FuelType.Diesel }, readingKm, Ruc(new DateOnly(2026, 10, 12), 96_000)), ObligationCode.Ruc);

        Assert.Equal(expected, ruc.Status);
    }

    [Fact]
    public void ALightRentalGetsACofAndNoWof()
    {
        var obligations = Obligations(Evaluate(_car with { Use = VehicleUse.Rental, GvmKg = 3_500 }));

        Assert.Equal([ObligationCode.Rego, ObligationCode.Cof], obligations);
    }

    [Theory]
    [InlineData(3_500, ObligationCode.Wof)] // Light: 3,500 kg or less.
    [InlineData(3_501, ObligationCode.Cof)] // Heavy.
    public void AHeavyVehicleGetsACof(int gvmKg, ObligationCode expected)
    {
        var obligations = Obligations(Evaluate(_car with { GvmKg = gvmKg, Use = VehicleUse.Commercial }));

        Assert.Equal([ObligationCode.Rego, expected], obligations.Take(2));
        Assert.DoesNotContain(expected == ObligationCode.Wof ? ObligationCode.Cof : ObligationCode.Wof, obligations);
    }

    [Fact]
    public void AnNswVehicleGetsRegistrationOnly()
    {
        var nsw = new VehicleFacts(Jurisdictions.NewSouthWales, VehicleUse.Commercial, 15_000, FuelType.Diesel, null, null);

        var items = EvaluateWithReading(nsw, 10_000, Rego(new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31)));

        Assert.Equal([ObligationCode.Rego], Obligations(items));
        Assert.Equal("au-nsw.rego", items[0].Rule.Code);
    }

    // NZTA, About RUC (checked 2026-12-11): diesel always; electric over 1,000 kg and up to 3,500 kg; any other fuel
    // over 3,500 kg GVM.
    [Theory]
    [InlineData(FuelType.Diesel, 900, true)]
    [InlineData(FuelType.Diesel, 3_500, true)]
    [InlineData(FuelType.Diesel, 3_501, true)]
    [InlineData(FuelType.Electric, 1_000, false)] // Very light electric vehicle.
    [InlineData(FuelType.Electric, 1_001, true)]
    [InlineData(FuelType.Electric, 3_500, true)]
    [InlineData(FuelType.Electric, 3_501, false)] // Heavy electric vehicle.
    [InlineData(FuelType.Petrol, 3_500, false)]
    [InlineData(FuelType.Petrol, 3_501, true)]
    [InlineData(FuelType.Hybrid, 3_500, false)]
    [InlineData(FuelType.Hybrid, 3_501, true)]
    [InlineData(FuelType.Other, 3_500, false)]
    [InlineData(FuelType.Other, 3_501, true)]
    public void RucDependsOnTheFuelAndTheGvm(FuelType fuel, int gvmKg, bool expected)
    {
        var obligations = Obligations(EvaluateWithReading(_car with { FuelType = fuel, GvmKg = gvmKg }, 1_000));

        Assert.Equal(expected, obligations.Contains(ObligationCode.Ruc));
    }

    [Fact]
    public void AWofIssuedBeforeTheRuleChangeKeepsItsPrintedExpiryAfterIt()
    {
        // FR-C5's named test: a WoF issued in October 2026 keeps its printed expiry after 1 November 2026 (FR-C4a).
        var record = Wof(new DateOnly(2026, 10, 15), new DateOnly(2027, 4, 15), "W-OCT");

        var after = Item(ComplianceEngine.Evaluate(_car, [record], null, new DateOnly(2026, 11, 2)), ObligationCode.Wof);

        Assert.Equal(new DateOnly(2027, 4, 15), after.DueDate);
        Assert.Equal(new DateOnly(2027, 4, 15), record.ExpiryDate);
    }

    [Fact]
    public void TheLatestRecordByIssueDateWinsOverAnOlderOneEnteredLater()
    {
        var newer = Wof(new DateOnly(2026, 8, 1), new DateOnly(2027, 8, 1), "NEW");
        var older = Wof(new DateOnly(2025, 8, 1), new DateOnly(2026, 8, 1), "OLD");

        var wof = Item(Evaluate(_car, newer, older), ObligationCode.Wof);

        Assert.Equal(new DateOnly(2027, 8, 1), wof.DueDate);
    }

    [Fact]
    public void OfTwoRecordsIssuedTheSameDayTheOneEnteredLastWins()
    {
        var first = Wof(new DateOnly(2026, 8, 1), new DateOnly(2027, 8, 1), "FIRST");
        var correction = Wof(new DateOnly(2026, 8, 1), new DateOnly(2027, 7, 31), "FIX");

        var wof = Item(Evaluate(_car, first, correction), ObligationCode.Wof);

        Assert.Equal(new DateOnly(2027, 7, 31), wof.DueDate);
    }

    [Theory]
    [InlineData(new DueItemStatus[0], ComplianceStatus.Ok)]
    [InlineData(new[] { DueItemStatus.Ok }, ComplianceStatus.Ok)]
    [InlineData(new[] { DueItemStatus.Ok, DueItemStatus.MissingData }, ComplianceStatus.Unknown)]
    [InlineData(new[] { DueItemStatus.MissingData, DueItemStatus.DueSoon }, ComplianceStatus.DueSoon)]
    [InlineData(new[] { DueItemStatus.DueSoon, DueItemStatus.Overdue, DueItemStatus.MissingData }, ComplianceStatus.Overdue)]
    public void TheWorstDueItemGivesTheVehicleStatus(DueItemStatus[] items, ComplianceStatus expected)
    {
        Assert.Equal(expected, ComplianceEngine.VehicleStatus(items));
    }

    [Theory]
    [InlineData(ObligationCode.Rego, true)]
    [InlineData(ObligationCode.Wof, true)]
    [InlineData(ObligationCode.Cof, true)]
    [InlineData(ObligationCode.Ruc, false)]
    public void AnOverdueRegistrationWofOrCofMakesTheVehicleNotRoadLegal(ObligationCode obligation, bool expected)
    {
        Assert.Equal(expected, ComplianceEngine.NotRoadLegal([(obligation, DueItemStatus.Overdue)]));
        Assert.False(ComplianceEngine.NotRoadLegal([(obligation, DueItemStatus.DueSoon)]));
    }

    [Fact]
    public void EveryRuleCitesAnOfficialSource()
    {
        Assert.All(ComplianceRules.All, r =>
        {
            Assert.StartsWith("https://www.", r.SourceUrl, StringComparison.Ordinal);
            Assert.True(r.SourceUrl.Contains("nzta.govt.nz", StringComparison.Ordinal) || r.SourceUrl.Contains("nsw.gov.au", StringComparison.Ordinal));
        });
        Assert.Equal(ComplianceRules.All.Count, ComplianceRules.All.Select(r => r.Code).Distinct().Count());
    }

    private static VehicleFacts Registered(DateOnly? nz, DateOnly? anywhere) =>
        _car with { FirstRegisteredNz = nz, FirstRegisteredAnywhere = anywhere };

    private static IReadOnlyList<DueItemResult> Evaluate(VehicleFacts vehicle, params RecordFacts[] records) =>
        ComplianceEngine.Evaluate(vehicle, records, null, _today);

    private static IReadOnlyList<DueItemResult> EvaluateWithReading(VehicleFacts vehicle, int? readingKm, params RecordFacts[] records) =>
        ComplianceEngine.Evaluate(vehicle, records, readingKm, _today);

    private static DueItemResult Item(IReadOnlyList<DueItemResult> items, ObligationCode obligation) =>
        Assert.Single(items, i => i.Rule.Obligation == obligation);

    private static List<ObligationCode> Obligations(IReadOnlyList<DueItemResult> items) => items.Select(i => i.Rule.Obligation).ToList();

    private static RecordFacts Rego(DateOnly issued, DateOnly expiry, string? number = null) => new(ObligationCode.Rego, issued, expiry, null, number);

    private static RecordFacts Wof(DateOnly issued, DateOnly expiry, string? number = null) => new(ObligationCode.Wof, issued, expiry, null, number);

    private static RecordFacts Cof(DateOnly issued, DateOnly expiry, string? number = null) => new(ObligationCode.Cof, issued, expiry, null, number);

    private static RecordFacts Ruc(DateOnly issued, int endKm, string? number = null) => new(ObligationCode.Ruc, issued, null, endKm, number);
}
