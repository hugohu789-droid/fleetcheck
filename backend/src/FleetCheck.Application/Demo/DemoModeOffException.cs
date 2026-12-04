namespace FleetCheck.Application.Demo;

/// <summary>A demo-only feature was asked for while demo mode is off (FR-A4). Returned as 404 problem details, as if it did not exist.</summary>
public sealed class DemoModeOffException() : Exception("Demo mode is off.");
