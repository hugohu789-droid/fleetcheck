using System.Reflection;
using System.Runtime.CompilerServices;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// docs/backend.md: Domain entities have private setters and change state through methods, so their
/// rules cannot be bypassed by setting a property.
/// </summary>
public class DomainEntityTests
{
    [Fact]
    public void DomainClassesHaveNoPublicSetters()
    {
        var violations = Layers.Domain.GetTypes()
            .Where(t => t.IsClass && !IsRecord(t) && t.GetCustomAttribute<CompilerGeneratedAttribute>() is null)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(p => p.SetMethod is { IsPublic: true })
                .Select(p => $"{t.FullName}.{p.Name}"))
            .ToList();

        Assert.True(violations.Count == 0,
            "Domain classes need private setters (init counts as public); change state through a method (docs/backend.md):\n  "
            + string.Join("\n  ", violations));
    }

    // Records are value objects: immutable, and compared by value. The compiler gives a record a
    // public "<Clone>$" method, which a class cannot declare.
    private static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null;
}
