namespace FleetCheck.Application.Demo;

/// <summary>
/// Demo mode (FR-A4): the demo organisations and accounts are seeded at start-up, and the login page can
/// list them. On in appsettings.json, because every environment so far is the demo release; a deployment
/// that is not a demo sets Demo__Enabled=false. Off when the setting is missing.
/// </summary>
/// <remarks>SPEC 8 lists demo mode among the settings of <c>system_parameter</c>; it moves there when system settings are built.</remarks>
public sealed class DemoOptions
{
    public const string Section = "Demo";

    public bool Enabled { get; set; }
}
