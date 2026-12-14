using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// SPEC FR-L1: the audit log is written by its interceptor alone, and no entity is saved with <c>Update</c> or
/// <c>Attach</c>, which the interceptor would not see. Not checked: setting an entry's <c>State</c>, which does the same
/// to an entity that was not loaded first.
/// </summary>
public class AuditLogTests
{
    private const string _interceptor = "FleetCheck.Infrastructure.Persistence.AuditLogInterceptor";
    private const string _context = "Microsoft.EntityFrameworkCore.DbContext";
    private const string _set = "Microsoft.EntityFrameworkCore.DbSet`1";

    // An entity saved through these has no stored values to compare with, so the interceptor sees no change.
    private static readonly (string, string)[] _unaudited =
    [
        .. new[] { "Update", "UpdateRange", "Attach", "AttachRange" }.SelectMany(method => new[] { (_context, method), (_set, method) }),
    ];

    // The field rows are made by these rows' own AddField, so making the rows is what counts.
    private static readonly (string, string)[] _rows =
    [
        ("FleetCheck.Domain.Logs.AuditLogEntry", ".ctor"),
        ("FleetCheck.Domain.Logs.PlatformAuditLogEntry", ".ctor"),
    ];

    [Fact]
    public void NoEntityIsSavedWithUpdateOrAttach() =>
        AssertNone(new BannedCallRule(_unaudited), "Load the entity and change it: one saved with Update or Attach is not audited (SPEC FR-L1)");

    [Fact]
    public void OnlyTheInterceptorMakesAuditRows() =>
        AssertNone(new BannedCallRule(_rows, type => type.FullName == _interceptor), "Audit rows are made only by AuditLogInterceptor, which drops any other (SPEC FR-L1)");

    [Fact]
    public void TheNamesUsedHereExist()
    {
        // A renamed type would leave the rules above checking nothing.
        Assert.NotNull(Layers.Infrastructure.GetType(_interceptor));
        Assert.All(_rows, row => Assert.NotNull(Layers.Domain.GetType(row.Item1)));
        Assert.Equal(_context, typeof(Microsoft.EntityFrameworkCore.DbContext).FullName);
        Assert.Equal(_set, typeof(Microsoft.EntityFrameworkCore.DbSet<>).FullName);
    }

    [Fact]
    public void TheRuleFindsACallOnAContextAndOnASet()
    {
        // A set is a generic type, whose name in the compiled code carries its argument.
        var rule = new BannedCallRule(_unaudited);

        Types.InAssembly(typeof(AuditLogTests).Assembly).Should().MeetCustomRule(rule).GetResult();

        Assert.Contains(rule.Violations, v => v.Contains("OnAContext calls", StringComparison.Ordinal));
        Assert.Contains(rule.Violations, v => v.Contains("OnASet calls", StringComparison.Ordinal));
    }

    // Never called: the calls the test above must find.
    private static class Unaudited
    {
        public static void OnAContext(Microsoft.EntityFrameworkCore.DbContext db, object entity) => db.Update(entity);

        public static void OnASet(Microsoft.EntityFrameworkCore.DbSet<object> set, object entity) => set.Attach(entity);
    }

    private static void AssertNone(BannedCallRule rule, string why)
    {
        foreach (var assembly in Layers.All)
        {
            Types.InAssembly(assembly).Should().MeetCustomRule(rule).GetResult();
        }

        Assert.True(rule.Violations.Count == 0, why + ":\n  " + string.Join("\n  ", rule.Violations));
    }
}
