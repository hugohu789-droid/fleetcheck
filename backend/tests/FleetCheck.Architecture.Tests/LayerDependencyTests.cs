using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// Layer rules from CLAUDE.md: Domain references nothing; Application references Domain;
/// Infrastructure references Application and Domain; Api references Application, and
/// Infrastructure only in Program.cs (service registration).
/// </summary>
public class LayerDependencyTests
{
    [Fact]
    public void DomainDoesNotUseOtherLayers()
    {
        AssertNoDependency(Layers.Domain, Layers.ApplicationNamespace, Layers.InfrastructureNamespace, Layers.ApiNamespace);
    }

    [Fact]
    public void ApplicationDoesNotUseInfrastructureOrApi()
    {
        AssertNoDependency(Layers.Application, Layers.InfrastructureNamespace, Layers.ApiNamespace);
    }

    [Fact]
    public void InfrastructureDoesNotUseApi()
    {
        AssertNoDependency(Layers.Infrastructure, Layers.ApiNamespace);
    }

    [Fact]
    public void ApiUsesInfrastructureOnlyInProgram()
    {
        var result = Types.InAssembly(Layers.Api)
            .ShouldNot().HaveDependencyOn(Layers.InfrastructureNamespace)
            .GetResult();

        // Program (and the compiler-generated types nested in it, such as Program/<>c for
        // lambdas) is where services are registered, so it may use Infrastructure.
        var failing = (result.FailingTypeNames ?? [])
            .Where(name => name != "Program" && !name.StartsWith("Program/", StringComparison.Ordinal))
            .ToList();

        Assert.True(failing.Count == 0,
            $"Only Program may use {Layers.InfrastructureNamespace}. Offending types:\n  {string.Join("\n  ", failing)}");
    }

    // NetArchTest only sees references that code actually uses: an unused ProjectReference is
    // dropped by the compiler and is invisible to it. Reading the project files closes that gap,
    // so a wrong reference fails here before any code starts using it.
    [Theory]
    [InlineData("src/FleetCheck.Domain/FleetCheck.Domain.csproj", new string[0])]
    [InlineData("src/FleetCheck.Application/FleetCheck.Application.csproj", new[] { "FleetCheck.Domain" })]
    [InlineData("src/FleetCheck.Infrastructure/FleetCheck.Infrastructure.csproj", new[] { "FleetCheck.Application", "FleetCheck.Domain" })]
    [InlineData("src/FleetCheck.Api/FleetCheck.Api.csproj", new[] { "FleetCheck.Application", "FleetCheck.Infrastructure" })]
    public void ProjectReferencesOnlyAllowedLayers(string projectPath, string[] allowed)
    {
        var project = XDocument.Load(Path.Combine(FindBackendRoot(), projectPath));
        // Include!: MSBuild requires the Include attribute on every ProjectReference.
        var referenced = project.Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToList();

        var notAllowed = referenced.Except(allowed).ToList();

        Assert.True(notAllowed.Count == 0,
            $"{projectPath} references projects its layer may not use: {string.Join(", ", notAllowed)}");
    }

    private static void AssertNoDependency(Assembly assembly, params string[] forbiddenNamespaces)
    {
        var result = Types.InAssembly(assembly)
            .ShouldNot().HaveDependencyOnAny(forbiddenNamespaces)
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"{assembly.GetName().Name} must not use {string.Join(", ", forbiddenNamespaces)}. Offending types:\n  "
            + string.Join("\n  ", result.FailingTypeNames ?? []));
    }

    private static string FindBackendRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "FleetCheck.sln")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find FleetCheck.sln above " + AppContext.BaseDirectory);
    }
}
