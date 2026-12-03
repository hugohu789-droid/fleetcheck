using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// CLAUDE.md: no system clock inside Domain. "Today" comes from IBusinessDate and is passed in,
/// so rules stay pure functions of their inputs.
/// </summary>
public class DomainClockTests
{
    private static readonly (string, string)[] _bannedMethods =
    [
        ("System.DateTime", "get_Now"),
        ("System.DateTime", "get_UtcNow"),
        ("System.DateTime", "get_Today"),
        ("System.DateTimeOffset", "get_Now"),
        ("System.DateTimeOffset", "get_UtcNow"),
        ("System.TimeProvider", "get_System"),
    ];

    [Fact]
    public void DomainDoesNotReadTheSystemClock()
    {
        var rule = new BannedCallRule(_bannedMethods);
        Types.InAssembly(Layers.Domain).Should().MeetCustomRule(rule).GetResult();

        Assert.True(rule.Violations.Count == 0,
            "Domain must not read the system clock; take the date as a parameter (IBusinessDate):\n  "
            + string.Join("\n  ", rule.Violations));
    }
}
