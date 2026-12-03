using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>CLAUDE.md: controllers are thin; no DbContext in controllers.</summary>
public class ControllerTests
{
    // Banning the whole EF Core namespace covers DbContext and DbSet; banning Infrastructure
    // covers the project's own DbContext subclass, whatever namespace it ends up in.
    [Fact]
    public void ControllersDoNotUseDbContext()
    {
        var result = Types.InAssembly(Layers.Api)
            .That().Inherit(typeof(Microsoft.AspNetCore.Mvc.ControllerBase))
            .Or().HaveNameEndingWith("Controller", StringComparison.Ordinal)
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", Layers.InfrastructureNamespace)
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Controllers must call a use case, not EF Core or Infrastructure. Offending types:\n  "
            + string.Join("\n  ", result.FailingTypeNames ?? []));
    }
}
