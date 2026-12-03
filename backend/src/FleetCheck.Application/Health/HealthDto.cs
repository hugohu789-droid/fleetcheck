namespace FleetCheck.Application.Health;

/// <summary>Result of GET /api/health.</summary>
/// <param name="Status"><c>ok</c> when every dependency is up, otherwise <c>degraded</c>.</param>
/// <param name="Version">API build version (assembly informational version).</param>
/// <param name="Database"><c>up</c> or <c>down</c>.</param>
public sealed record HealthDto(string Status, string Version, string Database);
