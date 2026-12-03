using System.Reflection;
using FleetCheck.Application.Health;

namespace FleetCheck.Api;

internal sealed class AppVersion : IAppVersion
{
    // The SDK sets the informational version to "<Version>+<commit SHA>", so a deployed build
    // can be traced back to its commit.
    public string Value { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";
}
