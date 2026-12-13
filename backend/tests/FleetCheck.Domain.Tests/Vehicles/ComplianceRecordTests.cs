using FleetCheck.Domain.Vehicles;

namespace FleetCheck.Domain.Tests.Vehicles;

/// <summary>specs/maintenance-and-usage.md, "Vehicle log", task 1: what a passed and a failed record may hold.</summary>
public class ComplianceRecordTests
{
    private static readonly DateOnly _issued = new(2026, 12, 12);
    private static readonly DateOnly _expiry = new(2027, 12, 12);

    [Theory]
    [InlineData(ObligationCode.Wof)]
    [InlineData(ObligationCode.Cof)]
    public void AnInspectionCanBeFailedWithAReasonAndNoExpiry(ObligationCode code)
    {
        var record = new ComplianceRecord(
            Guid.NewGuid(), code, _issued, null, null, null, null, InspectionResult.Failed, "  Worn front tyres ", " VTNZ ", " 1 Main Road ", 81_000);

        Assert.Equal(
            (InspectionResult.Failed, "Worn front tyres", "VTNZ", "1 Main Road", (int?)81_000),
            (record.Result, record.FailureReason, record.PlaceName, record.PlaceAddress, record.OdometerKm));
    }

    [Fact]
    public void ARecordIsPassedUnlessSaid()
    {
        var record = new ComplianceRecord(Guid.NewGuid(), ObligationCode.Wof, _issued, _expiry, null, null, null);

        Assert.Equal((InspectionResult.Passed, null, null, null, null), (record.Result, record.FailureReason, record.PlaceName, record.PlaceAddress, record.OdometerKm));
    }

    [Theory]
    [InlineData(ObligationCode.Rego, false, "Why", null)] // Registration is bought, not inspected.
    [InlineData(ObligationCode.Ruc, false, "Why", null)]
    [InlineData(ObligationCode.Wof, true, "Why", null)] // A failed inspection prints no expiry.
    [InlineData(ObligationCode.Wof, false, " ", null)]
    [InlineData(ObligationCode.Wof, false, null, null)]
    [InlineData(ObligationCode.Wof, false, "Why", -1)]
    [InlineData(ObligationCode.Wof, false, "Why", 2_000_001)]
    public void AWrongFailedRecordIsRefused(ObligationCode code, bool withExpiry, string? reason, int? odometerKm) =>
        Assert.Throws<ArgumentException>(() => new ComplianceRecord(
            Guid.NewGuid(), code, _issued, withExpiry ? _expiry : null, null, null, null, InspectionResult.Failed, reason, odometerKm: odometerKm));

    [Fact]
    public void APassedRecordHasNoReasonAndStillNeedsItsExpiry()
    {
        Assert.Throws<ArgumentException>(() => new ComplianceRecord(Guid.NewGuid(), ObligationCode.Wof, _issued, _expiry, null, null, null, failureReason: "Why"));
        Assert.Throws<ArgumentException>(() => new ComplianceRecord(Guid.NewGuid(), ObligationCode.Wof, _issued, null, null, null, null));
    }
}
