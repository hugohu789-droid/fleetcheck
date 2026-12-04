using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// SPEC 7.1 rule 2 and CLAUDE.md: IgnoreQueryFilters() switches off tenant isolation, so it may only be
/// called in the two types named here. Each is matched by its full name, so a type of the same name
/// elsewhere does not pass.
/// </summary>
public class QueryFilterTests
{
    // Matches every overload, including EF Core 10's IgnoreQueryFilters(filterKeys).
    private static readonly (string, string)[] _bannedMethods =
    [
        ("Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions", "IgnoreQueryFilters"),
    ];

    // The only types that may switch the tenant filter off, and why.
    private static readonly Dictionary<string, string> _allowedOwners = new()
    {
        ["FleetCheck.Infrastructure.Persistence.PlatformQuery"] = "Super Admin platform features; every call logged with the user and the reason.",
        ["FleetCheck.Infrastructure.Persistence.SignInLookup"] = "Sign-in (SPEC 7.1 rule 2): nobody has named an organisation yet. By email (FR-A1), returns only ID, organisation, password hash and status; by refresh-token hash (FR-A2), only token ID, user, organisation, family, expiry and revoked state.",
    };

    [Fact]
    public void IgnoreQueryFiltersIsOnlyCalledInPlatformQueryAndSignInLookup()
    {
        var violations = new List<string>();
        foreach (var assembly in Layers.All)
        {
            var rule = new BannedCallRule(_bannedMethods, isAllowedOwner: type => _allowedOwners.ContainsKey(type.FullName));
            Types.InAssembly(assembly).Should().MeetCustomRule(rule).GetResult();
            violations.AddRange(rule.Violations);
        }

        Assert.True(violations.Count == 0,
            "IgnoreQueryFilters() may only be called inside PlatformQuery and SignInLookup (SPEC 7.1 rule 2):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void EveryAllowedOwnerExists()
    {
        // A renamed or moved type would leave a stale entry that a future type of that name could use.
        var missing = _allowedOwners.Keys
            .Where(name => !Layers.All.Any(assembly => assembly.GetType(name) is not null))
            .ToList();

        Assert.True(missing.Count == 0, "Allow-list entries with no such type:\n  " + string.Join("\n  ", missing));
    }
}
