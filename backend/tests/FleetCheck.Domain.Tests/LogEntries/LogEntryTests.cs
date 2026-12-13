using FleetCheck.Domain.LogEntries;

namespace FleetCheck.Domain.Tests.LogEntries;

/// <summary>specs/maintenance-and-usage.md, "Vehicle log", task 2, criterion 1: the fields of each type.</summary>
public class LogEntryTests
{
    private static readonly DateOnly _day = new(2026, 12, 14);

    [Theory]
    [InlineData(LogEntryType.Tolls)]
    [InlineData(LogEntryType.Parking)]
    [InlineData(LogEntryType.Insurance)]
    [InlineData(LogEntryType.Cleaning)]
    [InlineData(LogEntryType.Compliance)]
    public void AnEntryWithNoFieldsOfItsOwnNeedsAnAmount(LogEntryType type)
    {
        Assert.Empty(new LogEntryDetails(_day, 10m).Check(type));
        Assert.Equal(["Amount"], Wrong(type, new LogEntryDetails(_day)));
        Assert.Equal(["Amount"], Wrong(type, new LogEntryDetails(_day, 0m)));
    }

    [Fact]
    public void EachTypeRequiresItsOwnFields()
    {
        Assert.Equal(["Amount", "Litres"], Wrong(LogEntryType.Fuel, new LogEntryDetails(_day)));
        Assert.Equal(["Amount", "Kwh"], Wrong(LogEntryType.Charging, new LogEntryDetails(_day)));
        Assert.Equal(["Title"], Wrong(LogEntryType.Other, new LogEntryDetails(_day)));
        foreach (var type in LogEntryTypes.Maintenance)
        {
            Assert.Equal(["Description"], Wrong(type, new LogEntryDetails(_day, Description: "  ")));
            Assert.Empty(new LogEntryDetails(_day, Description: "Brakes").Check(type));
        }
    }

    [Fact]
    public void AFieldOfAnotherTypeIsRefused()
    {
        var details = new LogEntryDetails(
            _day, 10m, Litres: 1m, IsFullTank: true, Kwh: 1m, ChargingPlace: ChargingPlace.Home, Description: "Oil",
            NextServiceDate: _day.AddDays(1), NextServiceKm: 10, Title: "Mats");

        Assert.Equal(
            ["Litres", "IsFullTank", "Kwh", "ChargingPlace", "Description", "NextServiceDate", "NextServiceKm", "Title"],
            Wrong(LogEntryType.Tolls, details));
        Assert.Equal(["Litres", "IsFullTank", "Kwh", "ChargingPlace", "NextServiceDate", "NextServiceKm", "Title"], Wrong(LogEntryType.Repair, details));
    }

    [Theory]
    [InlineData("0", null, true)] // Free charging.
    [InlineData("-0.01", null, false)]
    [InlineData("10", "10", true)]
    [InlineData("10", "10.01", false)]
    [InlineData("10", "-1", false)]
    [InlineData("10", "1.304", false)]
    [InlineData("10.005", null, false)]
    [InlineData("9999999.99", null, true)]
    [InlineData("10000000", null, false)]
    public void MoneyIsInCentsAndGstAtMostTheAmount(string amount, string? gst, bool valid)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var details = new LogEntryDetails(_day, decimal.Parse(amount, culture), gst is null ? null : decimal.Parse(gst, culture), Kwh: 5m);

        Assert.Equal(valid, details.Check(LogEntryType.Charging).Count == 0);
    }

    [Fact]
    public void GstNeedsAnAmountAndTheNextServiceIsLater()
    {
        Assert.Equal(["GstAmount"], Wrong(LogEntryType.Service, new LogEntryDetails(_day, GstAmount: 1m, Description: "Oil")));
        Assert.Equal(
            ["NextServiceDate", "NextServiceKm"],
            Wrong(LogEntryType.Service, new LogEntryDetails(_day, OdometerKm: 100, Description: "Oil", NextServiceDate: _day, NextServiceKm: 100)));
        Assert.Empty(new LogEntryDetails(_day, OdometerKm: 100, Description: "Oil", NextServiceDate: _day.AddDays(1), NextServiceKm: 101).Check(LogEntryType.Service));
    }

    [Fact]
    public void TextsAreTrimmedAndAFuelEntrySaysWhetherTheTankIsFull()
    {
        var entry = new LogEntry(Guid.NewGuid(), LogEntryType.Fuel, new LogEntryDetails(_day, 90m, Supplier: " BP ", Notes: "  ", Litres: 40.123m), "NZD");

        Assert.Equal(("BP", null, false, LogEntryStatus.Active), (entry.Supplier, entry.Notes, entry.IsFullTank, entry.Status));
    }

    [Fact]
    public void ARemovedEntryIsNotChangedAndAComplianceEntryKeepsItsRecordsDate()
    {
        var entry = new LogEntry(Guid.NewGuid(), LogEntryType.Tolls, new LogEntryDetails(_day, 3m), "NZD");
        entry.Remove();
        Assert.Throws<InvalidOperationException>(() => entry.Change(new LogEntryDetails(_day, 4m)));
        Assert.Throws<InvalidOperationException>(entry.Remove);

        var cost = new LogEntry(Guid.NewGuid(), LogEntryType.Compliance, new LogEntryDetails(_day, 70m), "NZD", Guid.NewGuid());
        cost.Change(new LogEntryDetails(_day, 75m));
        Assert.Throws<ArgumentException>(() => cost.Change(new LogEntryDetails(_day.AddDays(-1), 75m)));
        Assert.Equal((75m, _day), (cost.Amount, cost.Date));
    }

    [Fact]
    public void OnlyAComplianceEntryHasARecord()
    {
        Assert.Throws<ArgumentException>(() => new LogEntry(Guid.NewGuid(), LogEntryType.Compliance, new LogEntryDetails(_day, 70m), "NZD"));
        Assert.Throws<ArgumentException>(() => new LogEntry(Guid.NewGuid(), LogEntryType.Tolls, new LogEntryDetails(_day, 70m), "NZD", Guid.NewGuid()));
    }

    private static IEnumerable<string> Wrong(LogEntryType type, LogEntryDetails details) => details.Check(type).Select(e => e.Field);
}
