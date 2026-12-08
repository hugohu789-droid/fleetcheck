namespace FleetCheck.Application.Demo;

/// <summary>A demo account as the login page shows it (FR-A4), with the public demo password for one-click sign-in.</summary>
/// <param name="Role">The role's name, e.g. "Organisation Admin".</param>
/// <param name="Organisation">The name of its test organisation: every shared account belongs to one (FR-A4).</param>
public sealed record DemoAccountResponse(string Email, string DisplayName, string Role, string Organisation, string Password);
