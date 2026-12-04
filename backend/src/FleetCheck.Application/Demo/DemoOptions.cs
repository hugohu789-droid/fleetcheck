namespace FleetCheck.Application.Demo;

/// <summary>
/// Demo mode (FR-A4): the demo organisations and accounts are seeded at start-up, and the login page can
/// list them. Off by default (appsettings.json, and when the setting is missing), so a deployment that is
/// not the demo never seeds accounts with a public password; the demo turns it on with Demo__Enabled=true
/// (compose.yaml, infra/main.bicep).
/// </summary>
/// <remarks>SPEC 8 lists demo mode among the settings of <c>system_parameter</c>; it moves there when system settings are built.</remarks>
public sealed class DemoOptions
{
    public const string Section = "Demo";

    public bool Enabled { get; set; }
}
