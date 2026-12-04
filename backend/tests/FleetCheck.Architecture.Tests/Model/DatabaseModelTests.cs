using FleetCheck.Domain.Common;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FleetCheck.Architecture.Tests.Model;

/// <summary>
/// The rules in docs/database.md that can be read from the EF Core model. Each test lists every
/// violation, so one run shows all of them.
/// </summary>
public class DatabaseModelTests
{
    // Relationships allowed to cascade on delete: owned children only (docs/database.md).
    // Entries are "dependent table -> principal table".
    private static readonly HashSet<string> _cascadeAllowList = [];

    // Columns allowed to be jsonb: only where SPEC allows it (extra vehicle attributes, rule
    // parameters, settings). Entries are "table.column".
    private static readonly HashSet<string> _jsonbAllowList = [];

    // Columns allowed to be float or double. Money is numeric(12,2), never binary floating point;
    // anything else that needs floating point (e.g. GPS coordinates later) is listed here.
    private static readonly HashSet<string> _floatingPointAllowList = [];

    // Indexes on a tenant-owned table that may start with another column than tenant_id, each one an
    // exception recorded in docs/database.md. Entries are the index's database name, with the reason.
    private static readonly Dictionary<string, string> _notLedByTenantIdAllowList = new()
    {
        ["ux_refresh_token_token_hash"] = "Refresh finds a token by its hash before the organisation is known (SPEC 7.1 rule 2, SignInLookup).",
    };

    [Fact]
    public void ForeignKeysAreNamedAfterTheirTablesAndColumns()
    {
        // fk_<table>_<referenced table>_<columns> (docs/database.md), whatever order the entity
        // configurations ran in.
        var violations = EfModel.EntityTypes
            .SelectMany(e => e.GetForeignKeys())
            .Select(fk => (Actual: fk.GetConstraintName(), Expected: FleetCheckDbContext.ForeignKeyName(fk)))
            .Where(n => n.Actual != n.Expected)
            .Select(n => $"{n.Actual} should be {n.Expected}")
            .ToList();

        Assert.True(violations.Count == 0, "Foreign key names (docs/database.md):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void EveryTenantOwnedEntityHasTheTenantQueryFilter()
    {
        // SPEC 7.1 rule 2. What the filter does is tested against PostgreSQL in
        // Integration.Tests/TenantIsolation; this checks that no tenant-owned entity is left without it.
        var violations = EfModel.EntityTypes
            .Where(e => typeof(ITenantOwned).IsAssignableFrom(e.ClrType))
            .Where(e => e.FindDeclaredQueryFilter(FleetCheckDbContext.TenantFilter) is null)
            .Select(e => $"{e.GetTableName()}: no \"{FleetCheckDbContext.TenantFilter}\" query filter")
            .ToList();

        Assert.True(violations.Count == 0, "Tenant-owned entities (SPEC 7.1 rule 2):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void EveryTenantOwnedEntityMatchesTenantIdOnUpdateAndDelete()
    {
        // tenant_id as a concurrency token puts it in the WHERE clause of every UPDATE and DELETE, so
        // a row of another organisation is never written. Tested against PostgreSQL in
        // Integration.Tests/TenantIsolation (forged updates).
        var violations = EfModel.EntityTypes
            .Where(e => typeof(ITenantOwned).IsAssignableFrom(e.ClrType))
            .Where(e => e.FindProperty(nameof(ITenantOwned.TenantId))?.IsConcurrencyToken != true)
            .Select(e => $"{e.GetTableName()}: tenant_id is not a concurrency token")
            .ToList();

        Assert.True(violations.Count == 0, "Tenant-owned entities (SPEC 7.1 rule 3):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void EveryTenantOwnedTableHasTenantIdWithAForeignKeyAndLeadsEveryIndexWithIt()
    {
        var violations = new List<string>();
        foreach (var entity in EfModel.EntityTypes.Where(e => typeof(ITenantOwned).IsAssignableFrom(e.ClrType)))
        {
            var table = entity.GetTableName();
            var tenantId = entity.FindProperty(nameof(ITenantOwned.TenantId));
            if (tenantId is null || tenantId.IsNullable)
            {
                violations.Add($"{table}: tenant_id must exist and be NOT NULL");
                continue;
            }

            if (!entity.GetForeignKeys().Any(fk => fk.Properties.SequenceEqual([tenantId]) && fk.PrincipalEntityType.GetTableName() == "tenant"))
            {
                violations.Add($"{table}: tenant_id needs a foreign key to tenant");
            }

            if (!entity.GetIndexes().Any(i => i.Properties[0] == tenantId))
            {
                violations.Add($"{table}: needs an index that starts with tenant_id");
            }

            foreach (var index in entity.GetIndexes().Where(i => i.Properties[0] != tenantId && !_notLedByTenantIdAllowList.ContainsKey(i.GetDatabaseName()!))) // A relational model names every index.
            {
                violations.Add($"{table}: index {index.GetDatabaseName()} must start with tenant_id");
            }

            foreach (var key in entity.GetKeys().Where(k => !k.IsPrimaryKey() && k.Properties[0] != tenantId))
            {
                violations.Add($"{table}: unique constraint {key.GetName()} must start with tenant_id");
            }
        }

        Assert.True(violations.Count == 0, "Tenant-owned tables (docs/database.md):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void EveryIndexOnTheNotLedByTenantIdAllowListExistsOnATenantOwnedTable()
    {
        // A stale entry would quietly let a future index of that name through.
        var indexes = EfModel.EntityTypes
            .Where(e => typeof(ITenantOwned).IsAssignableFrom(e.ClrType))
            .SelectMany(e => e.GetIndexes())
            .Select(i => i.GetDatabaseName())
            .ToHashSet(StringComparer.Ordinal);
        var missing = _notLedByTenantIdAllowList.Keys.Where(name => !indexes.Contains(name)).ToList();

        Assert.True(missing.Count == 0, "Allow-list entries with no such index on a tenant-owned table:\n  " + string.Join("\n  ", missing));
    }

    [Fact]
    public void EveryForeignKeyHasAnIndex()
    {
        var violations = new List<string>();
        foreach (var entity in EfModel.EntityTypes)
        {
            var tenantId = typeof(ITenantOwned).IsAssignableFrom(entity.ClrType)
                ? entity.FindProperty(nameof(ITenantOwned.TenantId))
                : null;

            foreach (var foreignKey in entity.GetForeignKeys())
            {
                // An index covers the key when it starts with the key's columns; on a tenant-owned
                // table it may start with tenant_id first (docs/database.md).
                var covered = entity.GetIndexes().Any(i =>
                    StartsWith(i.Properties, foreignKey.Properties)
                    || (tenantId is not null && i.Properties[0] == tenantId && StartsWith(i.Properties.Skip(1).ToList(), foreignKey.Properties)));
                if (!covered)
                {
                    violations.Add($"{entity.GetTableName()}: foreign key {foreignKey.GetConstraintName()} has no index");
                }
            }
        }

        Assert.True(violations.Count == 0, "Foreign keys without an index (docs/database.md):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void ForeignKeysRestrictDeletesUnlessAllowListed()
    {
        var violations = EfModel.EntityTypes
            .SelectMany(e => e.GetForeignKeys())
            .Select(fk => (fk, name: $"{fk.DeclaringEntityType.GetTableName()} -> {fk.PrincipalEntityType.GetTableName()}"))
            .Where(x => x.fk.DeleteBehavior != DeleteBehavior.Restrict
                        && !(x.fk.DeleteBehavior == DeleteBehavior.Cascade && _cascadeAllowList.Contains(x.name)))
            .Select(x => $"{x.name}: ON DELETE {x.fk.DeleteBehavior}")
            .ToList();

        Assert.True(violations.Count == 0,
            "Foreign keys must be ON DELETE RESTRICT; cascade only for owned children on the allow-list (docs/database.md):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void NoDateTimeProperties()
    {
        var violations = AllProperties()
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(DateTime))
            .Select(EfModel.ColumnName)
            .ToList();

        Assert.True(violations.Count == 0,
            "Use DateOnly for calendar dates and DateTimeOffset (UTC) for events, never DateTime (docs/database.md, NFR-9a):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void NoFloatingPointColumnsOutsideTheAllowList()
    {
        var violations = AllProperties()
            .Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) is var t && (t == typeof(float) || t == typeof(double)))
            .Select(EfModel.ColumnName)
            .Where(c => !_floatingPointAllowList.Contains(c))
            .ToList();

        Assert.True(violations.Count == 0,
            "float or double column not on the allow-list; money is numeric(12,2) with a char(3) currency (docs/database.md):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void JsonbOnlyOnAllowListedColumns()
    {
        var violations = AllProperties()
            .Where(p => string.Equals(p.GetColumnType(), "jsonb", StringComparison.OrdinalIgnoreCase))
            .Select(EfModel.ColumnName)
            .Where(c => !_jsonbAllowList.Contains(c))
            .ToList();

        Assert.True(violations.Count == 0,
            "jsonb column not on the allow-list; jsonb only where SPEC allows it (docs/database.md):\n  "
            + string.Join("\n  ", violations));
    }

    private static IEnumerable<IProperty> AllProperties() => EfModel.EntityTypes.SelectMany(e => e.GetProperties());

    private static bool StartsWith(IReadOnlyList<IProperty> indexColumns, IReadOnlyList<IProperty> keyColumns) =>
        indexColumns.Count >= keyColumns.Count && indexColumns.Take(keyColumns.Count).SequenceEqual(keyColumns);
}
