using Mono.Cecil;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// specs/roles-and-permissions.md, 3.6: which vehicles a user may see is answered in one class, so every vehicle, due
/// item, record, reading and to-do read for a screen goes through it. Only the classes named here may read those tables
/// from the database context.
/// </summary>
public class VehicleScopeTests
{
    private const string _dbContext = "Microsoft.EntityFrameworkCore.DbContext";

    private static readonly HashSet<string> _tables =
    [
        "FleetCheck.Domain.Vehicles.Vehicle",
        "FleetCheck.Domain.Vehicles.ComplianceRecord",
        "FleetCheck.Domain.Vehicles.OdometerReading",
        "FleetCheck.Domain.Compliance.DueItem",
        "FleetCheck.Domain.Todos.Todo",
        "FleetCheck.Domain.LogEntries.LogEntry",
        "FleetCheck.Domain.Attachments.Attachment",
    ];

    // The generic methods of DbContext that read a table.
    private static readonly HashSet<string> _reads = ["Set", "Find", "FindAsync"];

    // The only classes that may read them directly, and why.
    private static readonly Dictionary<string, string> _allowed = new()
    {
        ["FleetCheck.Infrastructure.Vehicles.VisibleVehicles"] = "The one answer to which vehicles the user may see.",
        ["FleetCheck.Infrastructure.Compliance.ComplianceRecalculation"] = "The engine and the daily job: they work for no user, and answer nobody.",
        ["FleetCheck.Infrastructure.Demo.DemoSeeder"] = "Start-up: it rewrites the shared test organisations' data.",
    };

    [Fact]
    public void VehicleDataIsReadOnlyThroughVisibleVehicles()
    {
        var violations = Layers.All
            .SelectMany(assembly => DirectReads(assembly.Location))
            .Where(read => !_allowed.ContainsKey(read.Owner))
            .Select(read => $"{read.Owner} reads {read.Table}")
            .Distinct()
            .ToList();

        Assert.True(violations.Count == 0,
            "Read vehicles and what belongs to them through VisibleVehicles (specs/roles-and-permissions.md, 3.6):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void EveryAllowedClassReadsThemDirectly()
    {
        // Also shows that the scan finds such reads at all, and that no entry is left over for a class that stopped.
        var readers = DirectReads(Layers.Infrastructure.Location).Select(read => read.Owner).Distinct();

        Assert.Equal(_allowed.Keys.Order(StringComparer.Ordinal), readers.Order(StringComparer.Ordinal));
    }

    // From the compiled code, so an alias or a lambda hides nothing. Any mention counts, also as an expression tree's method.
    // Its limit: the table must be named in the call. A generic helper that reads Set<T>() is not seen, whoever calls it
    // with one of these types, so such a helper (PlatformQuery is one) must not be used for them.
    private static List<(string Owner, string Table)> DirectReads(string assembly)
    {
        using var module = ModuleDefinition.ReadModule(assembly);
        return
        [
            .. module.GetTypes()
                .SelectMany(type => type.Methods.Where(m => m.HasBody).Select(m => (Owner: Outermost(type), Method: m)))
                .SelectMany(m => m.Method.Body.Instructions.Select(i => (m.Owner, Called: i.Operand as GenericInstanceMethod)))
                .Where(c => c.Called is not null && _reads.Contains(c.Called.Name) && c.Called.DeclaringType.FullName == _dbContext)
                .SelectMany(c => c.Called!.GenericArguments.Select(a => (c.Owner, Table: a.FullName))) // Filtered above.
                .Where(c => _tables.Contains(c.Table)),
        ];
    }

    // Lambdas and async methods compile into nested types; the class they were written in is judged.
    private static string Outermost(TypeDefinition type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type.FullName;
    }
}
