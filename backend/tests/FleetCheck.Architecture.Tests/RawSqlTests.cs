using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// docs/backend.md, Raw SQL: ExecuteSql*, SqlQuery*, FromSqlRaw, ExecuteUpdate/ExecuteDelete and
/// GetDbConnection go around the tenant query filter, TenantOwnershipInterceptor, the audit columns or
/// SQL parameters. BannedApiAnalyzers already fails the build on them
/// (RS0030), but a #pragma can switch an analyzer off on one line; this test cannot be, so an allowed
/// use needs both the suppression and an entry here that a reviewer sees.
/// </summary>
public class RawSqlTests
{
    private const string _relationalDatabaseFacade = "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions";
    private const string _relationalQueryable = "Microsoft.EntityFrameworkCore.RelationalQueryableExtensions";
    private const string _queryable = "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions";

    // Matches every overload, async ones included.
    private static readonly (string, string)[] _rawSqlMethods =
    [
        (_relationalDatabaseFacade, "ExecuteSql"),
        (_relationalDatabaseFacade, "ExecuteSqlAsync"),
        (_relationalDatabaseFacade, "ExecuteSqlInterpolated"),
        (_relationalDatabaseFacade, "ExecuteSqlInterpolatedAsync"),
        (_relationalDatabaseFacade, "ExecuteSqlRaw"),
        (_relationalDatabaseFacade, "ExecuteSqlRawAsync"),
        (_relationalDatabaseFacade, "SqlQuery"),
        (_relationalDatabaseFacade, "SqlQueryRaw"),
        (_relationalQueryable, "FromSqlRaw"),
        (_queryable, "ExecuteUpdate"),
        (_queryable, "ExecuteUpdateAsync"),
        (_queryable, "ExecuteDelete"),
        (_queryable, "ExecuteDeleteAsync"),
        (_relationalDatabaseFacade, "GetDbConnection"),
    ];

    // Types allowed to call them, by full name, each with the reason. Empty: nothing needs raw SQL yet.
    private static readonly HashSet<string> _allowList = [];

    private const string _migrationsNamespace = "FleetCheck.Infrastructure.Persistence.Migrations";

    [Fact]
    public void RawSqlIsOnlyUsedInMigrationsAndOnTheAllowList()
    {
        var violations = new List<string>();
        foreach (var assembly in Layers.All)
        {
            var rule = new BannedCallRule(_rawSqlMethods,
                isAllowedOwner: type => type.Namespace == _migrationsNamespace || _allowList.Contains(type.FullName));
            Types.InAssembly(assembly).Should().MeetCustomRule(rule).GetResult();
            violations.AddRange(rule.Violations);
        }

        Assert.True(violations.Count == 0,
            "Raw SQL skips the tenant filter and the ownership check; it is allowed only in migrations and on the "
            + "allow-list in RawSqlTests (docs/backend.md, Raw SQL):\n  " + string.Join("\n  ", violations));
    }
}
