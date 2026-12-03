using System.Reflection;

namespace FleetCheck.Architecture.Tests;

/// <summary>The production assemblies and namespaces the architecture tests inspect.</summary>
internal static class Layers
{
    public const string DomainNamespace = "FleetCheck.Domain";
    public const string ApplicationNamespace = "FleetCheck.Application";
    public const string InfrastructureNamespace = "FleetCheck.Infrastructure";
    public const string ApiNamespace = "FleetCheck.Api";

    // Loaded by name rather than through typeof(SomeType): the layers have no types yet,
    // and the Api's Program class is internal. The test project references every layer,
    // so each assembly is in this project's output folder.
    public static Assembly Domain { get; } = Assembly.Load("FleetCheck.Domain");
    public static Assembly Application { get; } = Assembly.Load("FleetCheck.Application");
    public static Assembly Infrastructure { get; } = Assembly.Load("FleetCheck.Infrastructure");
    public static Assembly Api { get; } = Assembly.Load("FleetCheck.Api");

    public static IReadOnlyList<Assembly> All { get; } = [Domain, Application, Infrastructure, Api];
}
