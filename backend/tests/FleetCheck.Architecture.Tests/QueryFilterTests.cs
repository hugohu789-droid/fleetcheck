using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// SPEC 7.1 rule 2 and CLAUDE.md: IgnoreQueryFilters() switches off tenant isolation, so it may
/// only be called inside PlatformQuery (Super Admin features).
/// </summary>
public class QueryFilterTests
{
    // Matches every overload, including EF Core 10's IgnoreQueryFilters(filterKeys).
    private static readonly (string, string)[] _bannedMethods =
    [
        ("Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions", "IgnoreQueryFilters"),
    ];

    [Fact]
    public void IgnoreQueryFiltersIsOnlyCalledInPlatformQuery()
    {
        var violations = new List<string>();
        foreach (var assembly in Layers.All)
        {
            var rule = new BannedCallRule(_bannedMethods, isAllowedOwner: type => type.Name == "PlatformQuery");
            Types.InAssembly(assembly).Should().MeetCustomRule(rule).GetResult();
            violations.AddRange(rule.Violations);
        }

        Assert.True(violations.Count == 0,
            "IgnoreQueryFilters() may only be called inside PlatformQuery:\n  " + string.Join("\n  ", violations));
    }
}
