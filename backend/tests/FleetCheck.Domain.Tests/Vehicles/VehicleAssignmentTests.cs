using FleetCheck.Domain.Drivers;

namespace FleetCheck.Domain.Tests.Vehicles;

/// <summary>specs/vehicles.md, FR-V4: a driver's name, and the dates of an assignment.</summary>
public class VehicleAssignmentTests
{
    private static readonly DateOnly _today = new(2026, 12, 13);

    [Fact]
    public void ADriversNameIsTrimmedAndKeepsItsLimitsOnARenameToo()
    {
        var driver = new Driver($"  {new string('n', Driver.NameMaxLength)} ");
        Assert.Equal(Driver.NameMaxLength, driver.Name.Length);
        Assert.Equal(DriverStatus.Active, driver.Status);

        foreach (var wrong in new[] { "", "   ", new string('n', Driver.NameMaxLength + 1), "a\u0000b" })
        {
            Assert.Throws<ArgumentException>(() => new Driver(wrong));
            Assert.Throws<ArgumentException>(() => driver.Rename(wrong));
        }

        Assert.Equal(Driver.NameMaxLength, driver.Name.Length);
    }

    [Theory]
    [InlineData(-400, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AnAssignmentStartsTodayOrEarlier(int days, bool allowed)
    {
        var error = Record.Exception(() => New(_today.AddDays(days)));

        Assert.Equal(allowed, error is null);
        Assert.True(allowed || error is AssignmentDateException { IsStart: true });
    }

    [Theory]
    [InlineData(-11, false)] // The day before it started.
    [InlineData(-10, true)] // The day it started.
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AnAssignmentEndsFromItsStartToToday(int days, bool allowed)
    {
        var assignment = New(_today.AddDays(-10));

        var error = Record.Exception(() => assignment.End(_today.AddDays(days), _today));

        Assert.True(allowed ? error is null : error is AssignmentDateException { IsStart: false });
        Assert.Equal(allowed ? _today.AddDays(days) : null, assignment.EndDate);
    }

    [Fact]
    public void AnEndedAssignmentKeepsItsEnd()
    {
        var assignment = New(_today.AddDays(-10));
        assignment.End(_today.AddDays(-5), _today);

        Assert.Throws<InvalidOperationException>(() => assignment.End(_today, _today));
        Assert.Equal(_today.AddDays(-5), assignment.EndDate);
    }

    private static VehicleAssignment New(DateOnly start) => new(Guid.CreateVersion7(), Guid.CreateVersion7(), start, _today);
}
